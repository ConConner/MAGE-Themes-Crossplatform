using Avalonia.Controls;
using Avalonia.Interactivity;
using Microsoft.Extensions.DependencyInjection;
using mage.Warnings;
using System;
using System.Collections.Generic;
using System.Linq;

namespace mage.Options.Pages;

public partial class PageRules : UserControl, IReloadablePage
{
    /// <summary>A check box that remembers its rule (original: <c>RuleItem</c> in a CheckedListBox).</summary>
    public class RuleItem : CheckBox
    {
        protected override Type StyleKeyOverride => typeof(CheckBox);
        public IClipdataRule Rule { get; }
        public RuleItem(IClipdataRule rule, bool isChecked)
        {
            Rule = rule;
            Content = rule.Name;
            IsChecked = isChecked;
        }
    }

    private bool init = false;

    public PageRules()
    {
        InitializeComponent();
        checkBox_warnings_enabled.IsCheckedChanged += checkBox_warnings_enabled_CheckedChanged;
        LoadPage();
    }

    public void LoadPage()
    {
        init = true;
        checkBox_warnings_enabled.IsChecked = AppState.Config.WarningsEnabled;
        populateRulesList();
        init = false;
    }

    private void populateRulesList()
    {
        IEnumerable<IClipdataRule> allRules = AppState.Services.GetServices<IClipdataRule>().ToList();

        var zmExclusive = allRules.Where(r => r.ZmExclusive).ToList();
        var mfExclusive = allRules.Where(r => r.MfExclusive).ToList();
        var genericRules = allRules.Where(r => !r.MfExclusive && !r.ZmExclusive).ToList();

        grp_rules_mf.IsVisible = mfExclusive.Count > 0;
        grp_rules_zm.IsVisible = zmExclusive.Count > 0;

        // Populate each list
        PopulateBox(listBox_rules, genericRules);
        PopulateBox(listBox_rules_zm, zmExclusive);
        PopulateBox(listBox_rules_mf, mfExclusive);
    }

    private void ReloadRoomValidator()
    {
        FormMain.Instance?.RoomRuleValidationSettingsChanged();
    }

    private void PopulateBox(StackPanel clb, IEnumerable<IClipdataRule> rules)
    {
        clb.Children.Clear();

        foreach (var rule in rules)
        {
            // Check if enabled according to Config
            bool isEnabled = AppState.Config.IsRuleEnabled(rule.RuleKey);

            var item = new RuleItem(rule, isEnabled);
            item.IsCheckedChanged += SaveSettings;
            clb.Children.Add(item);
        }
    }

    private void checkBox_warnings_enabled_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (init) return;
        AppState.Config.WarningsEnabled = checkBox_warnings_enabled.IsChecked == true;
        ReloadRoomValidator();
    }

    public void SaveSettings(object sender, RoutedEventArgs e)
    {
        if (init) return;
        SaveBox(listBox_rules);
        SaveBox(listBox_rules_mf);
        SaveBox(listBox_rules_zm);
        ReloadRoomValidator();
    }

    private void SaveBox(StackPanel clb)
    {
        foreach (RuleItem item in clb.Children.OfType<RuleItem>())
        {
            AppState.Config.SetRuleEnabled(item.Rule.RuleKey, item.IsChecked == true);
        }
    }
}
