using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.Actions.RoomEditor;
using mage.UI;
using System;
using Bitmap = mage.Drawing.Bitmap;

namespace mage;

/// <summary>Port of <c>mage/FormEditEnemy.cs</c>: edits slot and property of one sprite of the room and shows its preview.</summary>
public partial class FormEditEnemy : Window
{
    // fields
    private EnemyList enemyList;
    private Spriteset spriteset;
    private VramObj vramObj;
    private int ssNum;
    private int enemyNum;

    private FormMain main;
    private Status status;
    private bool loading;

    public FormEditEnemy() { InitializeComponent(); }   // designer / XAML loader

    // constructor
    public FormEditEnemy(FormMain main, int enemyNum)
    {
        InitializeComponent();

        this.main = main;
        this.ssNum = main.EnemySet;
        this.enemyNum = enemyNum;

        Room room = main.Room;
        this.enemyList = room.enemyList;
        this.spriteset = room.spritesets[ssNum];
        this.vramObj = room.vramObj;

        Initialize();
    }

    private void Initialize()
    {
        status = StatusAdapter.Create(statusLabel_changes, button_apply);
        status.LoadNew();

        Enemy enemy = enemyList[enemyNum];

        loading = true;
        comboBox_slot.SelectedIndex = enemy.SlotNum;
        comboBox_prop.SelectedIndex = enemy.prop >> 4;
        loading = false;
        ValueChangedCore();   // (the combo boxes were changed while "loading": the preview still has to be drawn)
        loading = false;
    }

    private void ValueChanged(object sender, SelectionChangedEventArgs e) => ValueChangedCore();

    private void ValueChangedCore()
    {
        if (spriteset == null || comboBox_slot.SelectedIndex < 0 || comboBox_prop.SelectedIndex < 0) return;
        byte index = (byte)comboBox_slot.SelectedIndex;
        // get sprite ID
        byte spriteID;
        if (comboBox_prop.SelectedIndex == 0) { spriteID = index; }
        else { spriteID = spriteset.GetSpriteID(index); }
        label_IDval.Text = Hex.ToString(spriteID);

        button_editSprite.IsEnabled = spriteID < Version.NumOfSprites1;

        // try drawing preview
        if (index < spriteset.spriteIDs.Count)
        {
            int gfxRow = spriteset.GetGfxRow(index);
            SpriteGFX sp = new SpriteGFX(vramObj, gfxRow, spriteID, true);
            Bitmap img = sp.previewImg;

            pictureBox_preview.Image = img;
        }
        else { pictureBox_preview.Image = null; }
        pictureBox_preview.Refresh();

        if (!loading) { status.ChangeMade(); }
    }

    private void button_editSprite_Click(object sender, RoutedEventArgs e)
    {
        FormSprite form = new FormSprite(main, Hex.ToByte(label_IDval.Text));
        form.Show(this);
    }

    private void button_apply_Click(object sender, RoutedEventArgs e)
    {
        Enemy enemy = (Enemy)enemyList[enemyNum].Copy();
        enemy.prop = (byte)((comboBox_prop.SelectedIndex << 4) | (comboBox_slot.SelectedIndex + 1));

        EditRoomObject a = new EditRoomObject(enemy, enemyNum, false);
        main.PerformAction(a);

        status.Save();
    }

    private void button_close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
