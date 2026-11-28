using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia;
using mage.Controls;
using mage.Editors.NewEditors;
using mage.Platform;
using mage.UI;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace mage
{
    /// <summary>Sprite editor: sprite stats (health, damage, vulnerability, drops), graphics / palette pointers, AI offset and preview.</summary>
    public partial class FormSprite : Window, Editor
    {
        // fields
        private SpriteGFX currGfx;
        private SpriteStats currStats;

        private byte sprite1ID;
        private byte sprite2ID;
        private VramObj vramObj;

        private FormMain main;
        private ByteStream romStream;
        private Status status;
        private bool loading;
        private bool updatingValues;

        private bool preventCheckUnsaved = false;

        // the drop probability / percentage boxes (the original enumerated the Controls of the group box / panel)
        private HexTextBox[] dropProbBoxes;
        private TextBox[] dropPercentBoxes;

        // Properties
        private int SpriteID
        {
            get => spriteID;
            set
            {
                if (spriteID == value) return;
                if (!preventCheckUnsaved && status.UnsavedChanges && !CheckUnsaved())
                {
                    comboBox_sprite.SelectedIndex = spriteID;
                    return;
                }
                spriteID = value;
                LoadSprite((byte)comboBox_sprite.SelectedIndex);
            }
        }
        private int spriteID = -1;

        private int Type
        {
            get => type;
            set
            {
                if (type == value) return;
                if (status.UnsavedChanges && !CheckUnsaved())
                {
                    comboBox_type.SelectedIndex = type;
                    return;
                }
                type = value;
                preventCheckUnsaved = true;
                TypeChanged();
                preventCheckUnsaved = false;
            }
        }
        private int type = -1;

        // constructor
        /// <summary>Only for the XAML runtime loader / previewer – use the constructor with arguments.</summary>
        public FormSprite() { InitializeComponent(); }

        public FormSprite(FormMain main, byte spriteID) : this()
        {
            this.main = main;
            this.sprite1ID = spriteID;
            this.sprite2ID = 0;
            this.romStream = ROM.Stream;

            dropProbBoxes = new HexTextBox[] { textBox_healthX, textBox_missileX, textBox_redX, textBox_noDrop, textBox_smallHealth,
                textBox_largeHealth, textBox_missile, textBox_superMissile, textBox_powerBomb };
            dropPercentBoxes = new TextBox[] { textBox_healthXP, textBox_missileXP, textBox_redXP, textBox_noDropP, textBox_smallHealthP,
                textBox_largeHealthP, textBox_missileP, textBox_superMissileP, textBox_powerBombP };
            Closing += FormSprite_FormClosing;
            foreach (TextBox pb in dropPercentBoxes)
                pb.GetObservable(TextBox.TextProperty).Subscribe(_ => textBox_dropPercent_TextChanged(pb, EventArgs.Empty));

            if (sprite1ID >= Version.NumOfSprites1) sprite1ID = 0;

            // original: the status was created after the drop controls were (de)activated – here before, so TextChanged handlers can use it
            status = StatusAdapter.Create(statusLabel_changes, toolStripButton_apply);

            if (Version.IsMF)
            {
                EnableZMdrops(false);
            }
            else
            {
                EnableMFdrops(false);
                comboBox_reduction.IsEnabled = false;
                numericUpDown_gfxRows.IsEnabled = false;
            }

            comboBox_type.SelectedIndex = 0;
        }

        public void UpdateEditor()
        {
            if (!status.UnsavedChanges)
            {
                byte id = (byte)comboBox_sprite.SelectedIndex;
                LoadSprite(id);
            }
        }

        private void TypeChanged()
        {
            loading = true;

            byte spriteID;
            if (comboBox_type.SelectedIndex == 0)
            {
                if (Version.IsMF)
                {
                    EnableMFdrops(true);
                }
                UpdateNumOfSprites(Version.NumOfSprites1);
                spriteID = sprite1ID;
            }
            else
            {
                if (Version.IsMF)
                {
                    EnableMFdrops(false);
                    ClearDropsText();
                }
                UpdateNumOfSprites(Version.NumOfSprites2);
                spriteID = sprite2ID;
            }

            if (comboBox_sprite.SelectedIndex == spriteID)
            {
                LoadSprite(spriteID);
            }
            else
            {
                comboBox_sprite.SelectedIndex = spriteID;
            }
        }

        private void comboBox_type_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
        {
            if (comboBox_type.SelectedIndex < 0) { return; }
            Type = comboBox_type.SelectedIndex;
        }

        private void comboBox_sprite_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
        {
            // PORT-NOTE: removing the selected item of the list (type switch) reports index -1; WinForms code would call LoadSprite(255) – ignored here
            if (comboBox_sprite.SelectedIndex < 0) { return; }
            SpriteID = comboBox_sprite.SelectedIndex;
        }

        private void LoadSprite(byte spriteID)
        {
            loading = true;

            // primary
            if (comboBox_type.SelectedIndex == 0)
            {
                sprite1ID = spriteID;
                currStats = new SpriteStats(sprite1ID, true);
                vramObj = new VramObj(sprite1ID, true);
                currGfx = new SpriteGFX(vramObj, 0, sprite1ID, true);
                UpdateGraphics();
                int AIoffset = romStream.ReadPtr(Version.SpriteAI1Offset + sprite1ID * 4);
                textBox_AIoffset.Text = Hex.ToString(AIoffset);
            }
            // secondary
            else
            {
                sprite2ID = spriteID;
                currStats = new SpriteStats(sprite2ID, false);
                vramObj = new VramObj(sprite2ID, false);
                currGfx = new SpriteGFX(vramObj, 0, sprite2ID, false);
                UpdateGraphics();
                int AIoffset = romStream.ReadPtr(Version.SpriteAI2Offset + sprite2ID * 4);
                textBox_AIoffset.Text = Hex.ToString(AIoffset);
            }

            ShowStats();
            loading = false;
            status.LoadNew();
        }

        private void UpdateNumOfSprites(byte numOfSprites)
        {
            int currNum = comboBox_sprite.Items.Count;
            if (numOfSprites > currNum)
            {
                for (int i = currNum; i < numOfSprites; i++)
                {
                    comboBox_sprite.Items.Add(Hex.ToString(i));
                }
            }
            else if (numOfSprites < currNum)
            {
                for (int i = currNum - 1; i >= numOfSprites; i--)
                {
                    comboBox_sprite.Items.RemoveAt(i);
                }
            }
        }

        private void EnableMFdrops(bool enable)
        {
            textBox_healthX.IsEnabled = enable;
            textBox_missileX.IsEnabled = enable;
            textBox_redX.IsEnabled = enable;

            textBox_healthXP.IsEnabled = enable;
            textBox_missileXP.IsEnabled = enable;
            textBox_redXP.IsEnabled = enable;
        }

        private void EnableZMdrops(bool enable)
        {
            textBox_noDrop.IsEnabled = enable;
            textBox_smallHealth.IsEnabled = enable;
            textBox_largeHealth.IsEnabled = enable;
            textBox_missile.IsEnabled = enable;
            textBox_superMissile.IsEnabled = enable;
            textBox_powerBomb.IsEnabled = enable;

            textBox_noDropP.IsEnabled = enable;
            textBox_smallHealthP.IsEnabled = enable;
            textBox_largeHealthP.IsEnabled = enable;
            textBox_missileP.IsEnabled = enable;
            textBox_superMissileP.IsEnabled = enable;
            textBox_powerBombP.IsEnabled = enable;
        }

        private void ClearDropsText()
        {
            label_totalProb.Text = "–";
            label_totalPercent.Text = "-";
            textBox_healthX.Text = "";
            textBox_missileX.Text = "";
            textBox_redX.Text = "";
        }

        private void ShowStats()
        {
            textBox_health.Text = Hex.ToString(currStats.health);
            textBox_damage.Text = Hex.ToString(currStats.damage);

            // vulnerability
            byte vul = currStats.vulnerability;
            checkBox_chargeBeam.IsChecked = ((vul & 1) != 0);
            checkBox_beamAndBombs.IsChecked = ((vul & 2) != 0);
            checkBox_superMissiles.IsChecked = ((vul & 4) != 0);
            checkBox_missiles.IsChecked = ((vul & 8) != 0);
            checkBox_powerBombs.IsChecked = ((vul & 0x10) != 0);
            checkBox_speedScrew.IsChecked = ((vul & 0x20) != 0);
            checkBox_frozen.IsChecked = ((vul & 0x40) != 0);

            textBox_iceResistance.IsEnabled = !Version.IsMF;
            label_iceResistance.IsEnabled = !Version.IsMF;

            // drop probability
            if (Version.IsMF)
            {
                if (currStats.reduction == 0x11) { comboBox_reduction.SelectedIndex = 1; }
                else if (currStats.reduction == 0x12) { comboBox_reduction.SelectedIndex = 2; }
                else if (currStats.reduction == 0x13) { comboBox_reduction.SelectedIndex = 3; }
                else { comboBox_reduction.SelectedIndex = 0; }

                if (currStats.primary)
                {
                    textBox_healthX.Text = Hex.ToString(currStats.healthX);
                    textBox_missileX.Text = Hex.ToString(currStats.missileX);
                    textBox_redX.Text = Hex.ToString(currStats.redX);
                }
            }
            else
            {
                textBox_noDrop.Text = Hex.ToString(currStats.noDrop);
                textBox_smallHealth.Text = Hex.ToString(currStats.smallHealth);
                textBox_largeHealth.Text = Hex.ToString(currStats.largeHealth);
                textBox_missile.Text = Hex.ToString(currStats.missile);
                textBox_superMissile.Text = Hex.ToString(currStats.superMissile);
                textBox_powerBomb.Text = Hex.ToString(currStats.powerBomb);
                textBox_iceResistance.Text = Hex.ToString(currStats.iceResistance);
            }
        }

        private void UpdateGraphics()
        {
            if (currGfx.pSpriteID < 0x10)
            {
                groupBox_graphics.IsEnabled = false;
                textBox_gfxOffsetVal.Text = "";
                textBox_palOffsetVal.Text = "";
                numericUpDown_gfxRows.Minimum = 0;
                numericUpDown_gfxRows.Value = 0;
                pictureBox_preview.Image = null;
                return;
            }

            if (currGfx.primary)
            {
                groupBox_graphics.IsEnabled = true;
                int addVal = (sprite1ID - 0x10) * 4;
                int offset = Version.SpriteGfxOffset + addVal;
                int gfxOffset = romStream.ReadPtr(offset);
                offset = Version.SpritePaletteOffset + addVal;
                int palOffset = romStream.ReadPtr(offset);
                textBox_gfxOffsetVal.Text = Hex.ToString(gfxOffset);
                textBox_palOffsetVal.Text = Hex.ToString(palOffset);
                numericUpDown_gfxRows.Minimum = 1;
                numericUpDown_gfxRows.Value = currGfx.NumGfxRows;
            }
            else
            {
                groupBox_graphics.IsEnabled = false;
                textBox_gfxOffsetVal.Text = "";
                textBox_palOffsetVal.Text = "";
                numericUpDown_gfxRows.Minimum = 0;
                numericUpDown_gfxRows.Value = 0;
            }

            pictureBox_preview.Image = currGfx.previewImg;
        }

        private void UpdateDropTotal()
        {
            if (Version.IsMF && comboBox_type.SelectedIndex == 1) { return; }

            int total = 0;

            try
            {
                foreach (HexTextBox ctrl in dropProbBoxes)
                {
                    if (ctrl.IsEnabled)
                    {
                        total += Hex.ToUshort(ctrl.Text);
                    }
                }
            }
            catch
            {
                label_totalProb.Text = "–";
                label_totalProb.Classes.Set("warn", true);
                return;
            }

            label_totalProb.Text = Hex.ToString(total);
            if (total == 0x400 || total == 0)
            {
                label_totalProb.Classes.Set("warn", false);
            }
            else
            {
                label_totalProb.Classes.Set("warn", true);
                if (total < 0x400)
                {
                    label_totalProb.Text += " (too low)";
                }
                else
                {
                    label_totalProb.Text += " (too high)";
                }
            }
        }

        private void UpdatePercentageTotal()
        {
            if (Version.IsMF && comboBox_type.SelectedIndex == 1) { return; }

            double total = 0;

            try
            {
                foreach (TextBox ctrl in dropPercentBoxes)
                {
                    if (ctrl.IsEnabled) total += Math.Round(Convert.ToDouble(ctrl.Text, CultureInfo.CurrentCulture), 1);
                }
            }
            catch
            {
                label_totalPercent.Text = "-";
                label_totalPercent.Classes.Set("warn", true);
                return;
            }

            // sum of doubles: 33.3 + 33.3 + 33.4 = 99.99999999999999 -> round, show at most one decimal
            total = Math.Round(total, 1);
            label_totalPercent.Text = FormatPercent(total) + "%";
            if (total == 100 || total == 0) label_totalPercent.Classes.Set("warn", false);
            else
            {
                label_totalPercent.Classes.Set("warn", true);
            }
        }

        /// <summary>At most one decimal ("12.5", "100"), in the current culture like the parsing of the boxes.</summary>
        internal static string FormatPercent(double value) => value.ToString("0.#", CultureInfo.CurrentCulture);

        private void textBox_dropProb_TextChanged(object sender, EventArgs e)
        {
            if (status == null) { return; }
            UpdateDropTotal();
            if (!loading) { status.ChangeMade(); }

            if (updatingValues) return;
            updatingValues = true;
            try
            {
                //update percentage text field
                HexTextBox b = sender as HexTextBox;
                TextBox percentageBox = this.FindControl<TextBox>(b.Name + "P");

                double percentage = Math.Round((double)Hex.ToInt(b.Text) / 0x400 * 100, 1);
                percentageBox.Text = FormatPercent(percentage);
            }
            catch
            {

            }
            updatingValues = false;
        }

        private void textBox_dropPercent_TextChanged(object sender, EventArgs e)
        {
            if (status == null) { return; }
            UpdatePercentageTotal();
            if (!loading) status.ChangeMade();

            if (updatingValues) return;
            updatingValues = true;
            try
            {
                //update prob text field
                TextBox b = sender as TextBox;
                HexTextBox probBox = this.FindControl<HexTextBox>(b.Name.Remove(b.Name.Length - 1));

                int value = (int)Math.Round(0x400 * (Math.Round(Convert.ToDouble(b.Text, CultureInfo.CurrentCulture), 1) / 100), 0);
                probBox.Text = Hex.ToString(value);
            }
            catch
            {

            }
            updatingValues = false;
        }

                private void SpriteCheckChanged(object sender, RoutedEventArgs e) => SpriteValueChanged(sender, e);
        private void SpriteNumChanged(object sender, NumericUpDownValueChangedEventArgs e) => SpriteValueChanged(sender, e);
        private void SpriteSelChanged(object sender, SelectionChangedEventArgs e) => SpriteValueChanged(sender, e);

        private void SpriteValueChanged(object sender, EventArgs e)
        {
            if (status == null) { return; }
            if (!loading) { status.ChangeMade(); }
        }

        private void button_editGFX_Click(object sender, RoutedEventArgs e)
        {
            if (Version.IsMF)
                FormGraphicsNew.OpenGraphicsEditor(currGfx.GfxOffset, 32, currGfx.NumGfxRows * 2, currGfx.PalOffset);
            else
                FormGraphicsNew.OpenGraphicsEditor(currGfx.GfxOffset, 0, 0, currGfx.PalOffset);
        }

        private void button_editPalette_Click(object sender, RoutedEventArgs e)
        {
            FormPaletteNew.OpenPaletteEditor(false, (byte)comboBox_sprite.SelectedIndex);
        }

        private void button_apply_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // set values
                currStats.health = Hex.ToUshort(textBox_health.Text);
                currStats.damage = Hex.ToUshort(textBox_damage.Text);

                byte vul = 0;
                if (checkBox_chargeBeam.IsChecked == true) { vul |= 0x1; }
                if (checkBox_beamAndBombs.IsChecked == true) { vul |= 0x2; }
                if (checkBox_superMissiles.IsChecked == true) { vul |= 0x4; }
                if (checkBox_missiles.IsChecked == true) { vul |= 0x8; }
                if (checkBox_powerBombs.IsChecked == true) { vul |= 0x10; }
                if (checkBox_speedScrew.IsChecked == true) { vul |= 0x20; }
                if (checkBox_frozen.IsChecked == true) { vul |= 0x40; }
                currStats.vulnerability = vul;

                if (Version.IsMF)
                {
                    if (comboBox_reduction.SelectedIndex == 0) { currStats.reduction = 0x10; }
                    else if (comboBox_reduction.SelectedIndex == 1) { currStats.reduction = 0x11; }
                    else if (comboBox_reduction.SelectedIndex == 2) { currStats.reduction = 0x12; }
                    else { currStats.reduction = 0x13; }

                    if (currStats.primary)
                    {
                        currStats.healthX = Hex.ToUshort(textBox_healthX.Text);
                        currStats.missileX = Hex.ToUshort(textBox_missileX.Text);
                        currStats.redX = Hex.ToUshort(textBox_redX.Text);
                    }
                }
                else
                {
                    currStats.noDrop = Hex.ToUshort(textBox_noDrop.Text);
                    currStats.smallHealth = Hex.ToUshort(textBox_smallHealth.Text);
                    currStats.largeHealth = Hex.ToUshort(textBox_largeHealth.Text);
                    currStats.missile = Hex.ToUshort(textBox_missile.Text);
                    currStats.superMissile = Hex.ToUshort(textBox_superMissile.Text);
                    currStats.powerBomb = Hex.ToUshort(textBox_powerBomb.Text);
                    currStats.iceResistance = Hex.ToByte(textBox_iceResistance.Text);
                }

                // write stats
                currStats.Write();

                // write graphics
                if (currStats.primary && currGfx.pSpriteID > 0x10)
                {
                    int gfxOffset = Hex.ToInt(textBox_gfxOffsetVal.Text);
                    int palOffset = Hex.ToInt(textBox_palOffsetVal.Text);
                    int gfxRows = (int)numericUpDown_gfxRows.Value;

                    currGfx.Write(gfxOffset, palOffset, gfxRows);
                    pictureBox_preview.Image = currGfx.previewImg;
                }

                FormMain.UpdateEditors();
                status.Save();
            }
            catch (Exception ex)
            {
                MessageBox.Show("One of the values entered was not valid.\n\n" + ex.Message,
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void textBox_iceResistance_ValueChanged(object sender, EventArgs e)
        {
            if (status == null) { return; }
            if (!loading) { status.ChangeMade(); }
        }

        /// <summary>
        /// Prompts the user if they want to save the current changes or cancel.
        /// </summary>
        /// <returns>False if cancelled. True for other options. Saves if yes is clicked</returns>
        private bool CheckUnsaved()
        {
            DialogResult result = MessageBox.Show("Do you want to save changes to the Sprite?",
                "Unsaved Changes", MessageBoxButtons.YesNoCancel);
            if (result == DialogResult.Cancel) return false;
            if (result == DialogResult.Yes) button_apply_Click(null, null);
            return true;
        }

        private void FormSprite_FormClosing(object sender, WindowClosingEventArgs e)
        {
            if (!status.UnsavedChanges) return;
            if (!CheckUnsaved()) e.Cancel = true;
        }
    }
}
