using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using mage.Data;
using mage.Platform;
using mage.UI;
using System;

namespace mage;

public partial class FormTestRoom : MageDialog
{
    // fields
    private FormMain main;
    private sRamZm save;

    /// <summary>Only for the XAML runtime loader / previewer – use the constructor with arguments.</summary>
    public FormTestRoom() { InitializeComponent(); }

    // constructor
    public FormTestRoom(FormMain main, sRamZm save = null) : this()
    {
        if (save == null) save = new();
        this.save = save;
        this.main = main;

        SetPictures();

        btn_play.Click += button_go_Click;
        btn_cancel.Click += button_cancel_Click;
        foreach (PictureBoxInterpolation pb in new[] { chb_long, chb_charge, chb_ice, chb_wave, chb_plasma, chb_bombs })
            pb.Click += chb_beams_bombs_click;
        foreach (PictureBoxInterpolation pb in new[] { chb_varia, chb_gravity, chb_morph, chb_grip, chb_speed, chb_hijump, chb_screw, chb_space })
            pb.Click += chb_items_click;
        chb_debug.Click += chb_debug_Click;
        cbb_suit_type.SelectionChanged += cbb_suit_type_SelectedIndexChanged;

        SetUIValues();

        SetUIColors();
        ToggleSuitGraphic();
    }

    /// <summary>Sets the initial pictures that the WinForms designer assigned from the resources</summary>
    private void SetPictures()
    {
        pbx_Background.Picture = Properties.Resources.status_screen;
        btn_play.Picture = Properties.Resources.test_play;
        btn_cancel.Picture = Properties.Resources.test_cancel;
        pbx_suit.Picture = Properties.Resources.item_full_gravity;
        foreach (PictureBoxInterpolation pb in new[] { chb_long, chb_charge, chb_ice, chb_wave, chb_plasma, chb_bombs, chb_varia, chb_gravity, chb_morph,
            chb_grip, chb_speed, chb_hijump, chb_screw, chb_space, chb_debug })
        {
            pb.Picture = Properties.Resources.item_disabled;
        }
    }

    private void SetUIColors()
    {
        // game colours of the status screen (not theme colours)
        IBrush back = new SolidColorBrush(Color.FromRgb(0, 0, 0));
        IBrush fore = new SolidColorBrush(Color.FromRgb(0xbd, 0xff, 0xde));
        FontFamily font = main?.pfc ?? FontFamily.Default;

        foreach (TextBox tb in new[] { txb_missile_cur, txb_missile_max, txb_supers_cur, txb_supers_max, txb_energy_cur, txb_energy_max,
            txb_power_cur, txb_power_max, textBox_xPos, textBox_yPos })
        {
            tb.Background = back;
            tb.Foreground = fore;
            tb.CaretBrush = fore;
            tb.FontFamily = font;
            tb.BorderThickness = new Avalonia.Thickness(0);
        }

        cbb_suit_type.Background = back;
        cbb_suit_type.Foreground = Brushes.White;
    }

    private void SetUIValues()
    {
        textBox_xPos.Text = Hex.ToString(save.xPos);
        textBox_yPos.Text = Hex.ToString(save.yPos);
        if (save.DebugMenu) ItemToggle(chb_debug);

        cbb_suit_type.SelectedIndex = (int)save.Suit;
        int oldradix = Hex.radix;
        Hex.radix = 10;
        txb_energy_cur.Text = Hex.ToString(save.CurrentEnergy);
        txb_energy_max.Text = Hex.ToString(save.MaxEnergy);
        txb_missile_cur.Text = Hex.ToString(save.CurrentMissiles);
        txb_missile_max.Text = Hex.ToString(save.MaxMissiles);
        txb_supers_cur.Text = Hex.ToString(save.CurrentSupers);
        txb_supers_max.Text = Hex.ToString(save.MaxSupers);
        txb_power_cur.Text = Hex.ToString(save.CurrentPowerBombs);
        txb_power_max.Text = Hex.ToString(save.MaxPowerBombs);
        Hex.radix = oldradix;

        if (save.BeamBombs.HasFlag(BeamBombs.LongBeam)) ItemToggle(chb_long);
        if (save.BeamBombs.HasFlag(BeamBombs.IceBeam)) ItemToggle(chb_ice);
        if (save.BeamBombs.HasFlag(BeamBombs.WaveBeam)) ItemToggle(chb_wave);
        if (save.BeamBombs.HasFlag(BeamBombs.PlasmaBeam)) ItemToggle(chb_plasma);
        if (save.BeamBombs.HasFlag(BeamBombs.ChargeBeam)) ItemToggle(chb_charge);
        if (save.BeamBombs.HasFlag(BeamBombs.Bombs)) ItemToggle(chb_bombs);

        if (save.Items.HasFlag(Items.HiJump)) ItemToggle(chb_hijump);
        if (save.Items.HasFlag(Items.PowerGrip)) ItemToggle(chb_grip);
        if (save.Items.HasFlag(Items.MorphBall)) ItemToggle(chb_morph);
        if (save.Items.HasFlag(Items.SpeedBooster)) ItemToggle(chb_speed);
        if (save.Items.HasFlag(Items.ScrewAttack)) ItemToggle(chb_screw);
        if (save.Items.HasFlag(Items.SpaceJump)) ItemToggle(chb_space);
        if (save.Items.HasFlag(Items.VariaSuit)) ItemToggle(chb_varia);
        if (save.Items.HasFlag(Items.GravitySuit)) ItemToggle(chb_gravity);
    }

    /// <summary>Test hook: the dialog closes after the test ROM was written (and the emulator started) like the original.</summary>
    public void button_go_Click(object sender, EventArgs e)
    {
        try
        {
            bool debug = chb_debug.Checked;
            byte xPos = Hex.ToByte(textBox_xPos.Text);
            byte yPos = Hex.ToByte(textBox_yPos.Text);

            save.Suit = (Suit)cbb_suit_type.SelectedIndex;

            int oldradix = Hex.radix;
            Hex.radix = 10;
            try
            {
                save.CurrentEnergy = Hex.ToUshort(txb_energy_cur.Text);
                save.MaxEnergy = Hex.ToUshort(txb_energy_max.Text);
                save.CurrentMissiles = Hex.ToUshort(txb_missile_cur.Text);
                save.MaxMissiles = Hex.ToUshort(txb_missile_max.Text);
                save.CurrentSupers = Hex.ToByte(txb_supers_cur.Text);
                save.MaxSupers = Hex.ToByte(txb_supers_max.Text);
                save.CurrentPowerBombs = Hex.ToByte(txb_power_cur.Text);
                save.MaxPowerBombs = Hex.ToByte(txb_power_max.Text);
            }
            finally
            {
                // PORT-NOTE: the original leaves Hex.radix at 10 when one of the values is invalid (the exception skipped the reset)
                Hex.radix = oldradix;
            }

            Test.Room(main, debug, xPos, yPos, save);

            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            MessageBox.Show("One of the values entered was not valid.\n\n" + ex.Message,
                "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void button_cancel_Click(object sender, EventArgs e)
    {
        DialogResult = DialogResult.Cancel;
    }

    private void ItemToggle(PictureBoxInterpolation sender)
    {
        sender.Checked = !sender.Checked;
        if (sender.Checked) { sender.Picture = Properties.Resources.item_enabled; }
        else sender.Picture = Properties.Resources.item_disabled;
    }

    private void ToggleSuitGraphic()
    {
        if (cbb_suit_type.SelectedIndex == (int)Suit.Suitless) pbx_suit.Picture = Properties.Resources.item_zero;
        else if (cbb_suit_type.SelectedIndex == (int)Suit.FullPower)
        {
            if (chb_gravity.Checked) pbx_suit.Picture = Properties.Resources.item_full_gravity;
            else if (chb_varia.Checked) pbx_suit.Picture = Properties.Resources.item_full_varia;
            else pbx_suit.Picture = Properties.Resources.item_full_power;
        }
        else
        {
            if (chb_gravity.Checked) pbx_suit.Picture = Properties.Resources.item_gravity;
            else if (chb_varia.Checked) pbx_suit.Picture = Properties.Resources.item_varia;
            else pbx_suit.Picture = Properties.Resources.item_power;
        }
    }

    private void chb_beams_bombs_click(object sender, EventArgs e)
    {
        PictureBoxInterpolation pb = sender as PictureBoxInterpolation;
        ItemToggle(pb);

        //Adjusting value
        BeamBombs bb = (BeamBombs)Enum.Parse(typeof(BeamBombs), pb.Tag.ToString());
        if (!pb.Checked) save.BeamBombs &= ~bb;
        else save.BeamBombs |= bb;
    }

    private void chb_items_click(object sender, EventArgs e)
    {
        PictureBoxInterpolation pb = sender as PictureBoxInterpolation;
        ItemToggle(pb);

        //Adjusting value
        Items bb = (Items)Enum.Parse(typeof(Items), pb.Tag.ToString());
        if (!pb.Checked) save.Items &= ~bb;
        else save.Items |= bb;

        //Toggling suit graphics
        ToggleSuitGraphic();
    }

    private void chb_debug_Click(object sender, EventArgs e)
    {
        PictureBoxInterpolation pb = sender as PictureBoxInterpolation;
        ItemToggle(pb);
    }

    private void cbb_suit_type_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        ToggleSuitGraphic();
    }
}
