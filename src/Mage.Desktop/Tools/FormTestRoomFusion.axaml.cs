using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using mage.Data;
using mage.Platform;
using mage.UI;
using System;

namespace mage;

public partial class FormTestRoomFusion : MageDialog
{
    // fields
    private FormMain main;
    private sRamMf save;

    /// <summary>Only for the XAML runtime loader / previewer – use the constructor with arguments.</summary>
    public FormTestRoomFusion() { InitializeComponent(); }

    // constructor
    public FormTestRoomFusion(FormMain main, sRamMf save = null) : this()
    {
        if (save == null) save = new();
        this.save = save;
        this.main = main;

        SetPictures();

        btn_play.Click += button_go_Click;
        btn_cancel.Click += button_cancel_Click;
        foreach (PictureBoxInterpolation pb in new[] { chb_charge, chb_wide, chb_plasma, chb_wave, chb_ice })
            pb.Click += chb_beam_status_Clicked;
        foreach (PictureBoxInterpolation pb in new[] { chb_missile, chb_super, chb_ice_missiles, chb_diffusion, chb_bombs, chb_pbs })
            pb.Click += chb_missile_bomb_status_Clicked;
        foreach (PictureBoxInterpolation pb in new[] { chb_hijump, chb_speed, chb_space, chb_screw, chb_varia, chb_gravity, chb_morph })
            pb.Click += chb_suit_misc_Clicked;
        chb_debug.Click += chb_debug_Click;
        cbb_lock_level.SelectionChanged += cbb_suit_type_SelectedIndexChanged;

        SetUIValues();

        SetUIColors();
    }

    /// <summary>Sets the initial pictures that the WinForms designer assigned from the resources</summary>
    private void SetPictures()
    {
        pbx_Background.Picture = Properties.Resources.status_screen_fusion;
        pbx_extension.Picture = Properties.Resources.status_screen_fusion_extension;
        pbx_lock_display.Picture = Properties.Resources.lock_fusion_0;
        btn_play.Picture = Properties.Resources.test_play_fusion;
        btn_cancel.Picture = Properties.Resources.test_cancel_fusion;
        foreach (PictureBoxInterpolation pb in new[] { chb_wide, chb_charge, chb_ice, chb_ice_missiles, chb_wave, chb_plasma, chb_varia, chb_gravity, chb_morph,
            chb_diffusion, chb_speed, chb_hijump, chb_screw, chb_space, chb_super, chb_pbs })
        {
            pb.Picture = Properties.Resources.item_disabled_fusion;
        }
        foreach (PictureBoxInterpolation pb in new[] { chb_bombs, chb_missile, chb_debug })
        {
            pb.Picture = Properties.Resources.item_disabled_fusion_secondary;
        }
    }

    private void SetUIColors()
    {
        // game colours of the status screen (not theme colours)
        IBrush numBack = new SolidColorBrush(Color.FromRgb(0x21, 0x21, 0x4A));
        IBrush numFore = new SolidColorBrush(Color.FromRgb(0x10, 0xFF, 0x84));
        IBrush posBack = new SolidColorBrush(Color.FromRgb(0x10, 0x29, 0xC6));
        IBrush posFore = new SolidColorBrush(Color.FromRgb(0x10, 0xFF, 0xFF));
        FontFamily font = main?.pfc ?? FontFamily.Default;

        foreach (TextBox tb in new[] { txb_missile_cur, txb_missile_max, txb_energy_cur, txb_energy_max, txb_power_cur, txb_power_max })
        {
            tb.Background = numBack;
            tb.Foreground = numFore;
            tb.CaretBrush = numFore;
        }
        foreach (TextBox tb in new[] { textBox_xPos, textBox_yPos, textBox_event })
        {
            tb.Background = posBack;
            tb.Foreground = posFore;
            tb.CaretBrush = posFore;
        }
        foreach (TextBox tb in new[] { txb_missile_cur, txb_missile_max, txb_energy_cur, txb_energy_max, txb_power_cur, txb_power_max,
            textBox_xPos, textBox_yPos, textBox_event })
        {
            tb.FontFamily = font;
            tb.BorderThickness = new Avalonia.Thickness(0);
        }

        cbb_lock_level.Background = numBack;
        cbb_lock_level.Foreground = posFore;
        cbb_lock_level.BorderBrush = posFore;
    }

    private void SetUIValues()
    {
        textBox_xPos.Text = Hex.ToString(save.xPos);
        textBox_yPos.Text = Hex.ToString(save.yPos);
        textBox_event.Text = Hex.ToString(save.EventCounter);
        if (save.DebugMenu) ItemToggle(chb_debug);

        int oldradix = Hex.radix;
        Hex.radix = 10;
        txb_energy_cur.Text = Hex.ToString(save.CurrentEnergy);
        txb_energy_max.Text = Hex.ToString(save.MaxEnergy);
        txb_missile_cur.Text = Hex.ToString(save.CurrentMissiles);
        txb_missile_max.Text = Hex.ToString(save.MaxMissiles);
        txb_power_cur.Text = Hex.ToString(save.CurrentPowerBombs);
        txb_power_max.Text = Hex.ToString(save.MaxPowerBombs);
        Hex.radix = oldradix;

        int selectedLockLevel = (byte)save.SecurityHatchLevel == 0xFF ? 5 : (byte)save.SecurityHatchLevel;
        cbb_lock_level.SelectedIndex = selectedLockLevel;

        if (save.BeamStatus.HasFlag(BeamStatus.ChargeBeam)) ItemToggle(chb_charge);
        if (save.BeamStatus.HasFlag(BeamStatus.WideBeam)) ItemToggle(chb_wide);
        if (save.BeamStatus.HasFlag(BeamStatus.PlasmaBeam)) ItemToggle(chb_plasma);
        if (save.BeamStatus.HasFlag(BeamStatus.WaveBeam)) ItemToggle(chb_wave);
        if (save.BeamStatus.HasFlag(BeamStatus.IceBeam)) ItemToggle(chb_ice);

        if (save.MissileBombStatus.HasFlag(MissileBombStatus.Missiles)) ItemToggle(chb_missile);
        if (save.MissileBombStatus.HasFlag(MissileBombStatus.SuperMissiles)) ItemToggle(chb_super);
        if (save.MissileBombStatus.HasFlag(MissileBombStatus.IceMissiles)) ItemToggle(chb_ice_missiles);
        if (save.MissileBombStatus.HasFlag(MissileBombStatus.DiffusionMissiles)) ItemToggle(chb_diffusion);
        if (save.MissileBombStatus.HasFlag(MissileBombStatus.Bombs)) ItemToggle(chb_bombs);
        if (save.MissileBombStatus.HasFlag(MissileBombStatus.PowerBombs)) ItemToggle(chb_pbs);

        if (save.SuitMiscStatus.HasFlag(SuitMiscStatus.HiJump)) ItemToggle(chb_hijump);
        if (save.SuitMiscStatus.HasFlag(SuitMiscStatus.SpeedBooster)) ItemToggle(chb_speed);
        if (save.SuitMiscStatus.HasFlag(SuitMiscStatus.SpaceJump)) ItemToggle(chb_space);
        if (save.SuitMiscStatus.HasFlag(SuitMiscStatus.ScrewAttack)) ItemToggle(chb_screw);
        if (save.SuitMiscStatus.HasFlag(SuitMiscStatus.VariaSuit)) ItemToggle(chb_varia);
        if (save.SuitMiscStatus.HasFlag(SuitMiscStatus.GravitySuit)) ItemToggle(chb_gravity);
        if (save.SuitMiscStatus.HasFlag(SuitMiscStatus.MorphBall)) ItemToggle(chb_morph);
    }

    public void button_go_Click(object sender, EventArgs e)
    {
        try
        {
            bool debug = chb_debug.Checked;
            byte xPos = Hex.ToByte(textBox_xPos.Text);
            byte yPos = Hex.ToByte(textBox_yPos.Text);
            save.EventCounter = Hex.ToByte(textBox_event.Text);

            int oldradix = Hex.radix;
            Hex.radix = 10;
            try
            {
                save.CurrentEnergy = Hex.ToUshort(txb_energy_cur.Text);
                save.MaxEnergy = Hex.ToUshort(txb_energy_max.Text);
                save.CurrentMissiles = Hex.ToUshort(txb_missile_cur.Text);
                save.MaxMissiles = Hex.ToUshort(txb_missile_max.Text);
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
        if (sender.Name == chb_bombs.Name || sender.Name == chb_missile.Name || sender.Name == chb_debug.Name)
        {
            if (sender.Checked) { sender.Picture = Properties.Resources.item_enabled_fusion_secondary; }
            else sender.Picture = Properties.Resources.item_disabled_fusion_secondary;
            return;
        }

        if (sender.Checked) { sender.Picture = Properties.Resources.item_enabled_fusion; }
        else sender.Picture = Properties.Resources.item_disabled_fusion;
    }

    private void chb_beam_status_Clicked(object sender, EventArgs e)
    {
        if (sender is not PictureBoxInterpolation pb) return;
        ItemToggle(pb);

        //Adjusting value
        BeamStatus bb = (BeamStatus)Enum.Parse(typeof(BeamStatus), pb.Tag.ToString());
        if (!pb.Checked) save.BeamStatus &= ~bb;
        else save.BeamStatus |= bb;
    }

    private void chb_suit_misc_Clicked(object sender, EventArgs e)
    {
        if (sender is not PictureBoxInterpolation pb) return;
        ItemToggle(pb);

        //Adjusting value
        SuitMiscStatus bb = (SuitMiscStatus)Enum.Parse(typeof(SuitMiscStatus), pb.Tag.ToString());
        if (!pb.Checked) save.SuitMiscStatus &= ~bb;
        else save.SuitMiscStatus |= bb;
    }

    private void chb_missile_bomb_status_Clicked(object sender, EventArgs e)
    {
        if (sender is not PictureBoxInterpolation pb) return;
        ItemToggle(pb);

        //Adjusting value
        MissileBombStatus bb = (MissileBombStatus)Enum.Parse(typeof(MissileBombStatus), pb.Tag.ToString());
        if (!pb.Checked) save.MissileBombStatus &= ~bb;
        else save.MissileBombStatus |= bb;
    }

    private void chb_debug_Click(object sender, EventArgs e)
    {
        if (sender is not PictureBoxInterpolation pb) return;
        ItemToggle(pb);
        save.DebugMenu = chb_debug.Checked;
    }

    private void cbb_suit_type_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        byte value = (byte)cbb_lock_level.SelectedIndex;
        value = (byte)(value == 5 ? 0xFF : value);
        save.SecurityHatchLevel = (SecurityHatchLevel)value;

        switch (save.SecurityHatchLevel)
        {
            case SecurityHatchLevel.White:
                pbx_lock_display.Picture = Properties.Resources.lock_fusion_0;
                break;
            case SecurityHatchLevel.Level1:
                pbx_lock_display.Picture = Properties.Resources.lock_fusion_1;
                break;
            case SecurityHatchLevel.Level2:
                pbx_lock_display.Picture = Properties.Resources.lock_fusion_2;
                break;
            case SecurityHatchLevel.Level3:
                pbx_lock_display.Picture = Properties.Resources.lock_fusion_3;
                break;
            case SecurityHatchLevel.Level4:
                pbx_lock_display.Picture = Properties.Resources.lock_fusion_4;
                break;
            case SecurityHatchLevel.NoHatches:
                pbx_lock_display.Picture = Properties.Resources.lock_fusion_0;
                break;
        }
    }
}
