using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using mage.Data;
using mage.Platform;
using mage.UI;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;

namespace mage;

/// <summary>Credits editor (port of <c>mage/Editors/FormCredits.cs</c>): grid of credit lines (type + text, max 35 chars).</summary>
public partial class FormCredits : Window
{
    /// <summary>Monospace font of the text column (original: Consolas 9.75).</summary>
    public static readonly FontFamily MonoFont = new FontFamily("Cascadia Mono, Consolas, Menlo, DejaVu Sans Mono, monospace");
    public static readonly CreditsEntryType[] EntryTypes = Enum.GetValues<CreditsEntryType>();

    Status Status;
    Credits LoadedCredits;

    // Avalonia's DataGrid listens to INotifyCollectionChanged, which BindingList (Core) does not implement -> the grid works on this mirror
    // and the entries are copied back into LoadedCredits.Entries before they are written / exported.
    readonly ObservableCollection<CreditsEntry> rows = new();
    bool validating;
    DataGridColumn colText;   // (x:Name on a DataGridColumn does not generate a field)

    public FormCredits()
    {
        InitializeComponent();

        Status = StatusAdapter.Create(statusLabel_changes, button_apply);
        if (ROM.Stream == null) return;   // no ROM loaded (designer)

        LoadedCredits = new(ROM.Stream, Version.CreditsOffset);
        InitializeColumns();

        Closing += FormCredits_FormClosing;
    }

    private void InitializeColumns()
    {
        foreach (CreditsEntry entry in LoadedCredits.Entries) rows.Add(entry);

        colText = dataGrid_credits.Columns[1];
        var textColumn = (DataGridTextColumn)colText;
        textColumn.FontFamily = MonoFont;
        if (!Version.IsMF) textColumn.CellStyleClasses.Add("centered");
        dataGrid_credits.ItemsSource = rows;
        rows.CollectionChanged += (_, _) => Status.ChangeMade();
    }

    /// <summary>Copies the grid's lines back into the Core list (the Core object is what gets written).</summary>
    private void SyncEntries()
    {
        LoadedCredits.Entries.RaiseListChangedEvents = false;
        LoadedCredits.Entries.Clear();
        foreach (CreditsEntry e in rows) LoadedCredits.Entries.Add(e);
        LoadedCredits.Entries.RaiseListChangedEvents = true;
        LoadedCredits.Entries.ResetBindings();
    }

    private bool CheckUnsaved()
    {
        DialogResult result = MessageBox.Show("Do you want to save changes to the Credits?",
            "Unsaved Changes", MessageBoxButtons.YesNoCancel);
        if (result == DialogResult.Cancel) return false;
        if (result == DialogResult.Yes) Save();
        return true;
    }

    private bool ApplyPendingChanges()
    {
        try { return dataGrid_credits.CommitEdit(DataGridEditingUnit.Row, true); }
        catch { return false; }
    }

    private void Save()
    {
        if (!ApplyPendingChanges()) return;
        Status.Save();
        SyncEntries();
        LoadedCredits.Write(ROM.Stream);
    }

    #region Events
    private void dataGrid_credits_PreparingCellForEdit(object sender, DataGridPreparingCellForEditEventArgs e)
    {
        if (e.Column == colText && e.EditingElement is TextBox tb)
        {
            tb.TextChanged -= cellTextBox_TextChanged;
            tb.TextChanged += cellTextBox_TextChanged;
            cellTextBox_TextChanged(tb, null);
        }
    }

    private void cellTextBox_TextChanged(object sender, EventArgs e)
    {
        var tb = (TextBox)sender;
        bool tooLong = (tb.Text ?? "").Length > 35;
        if (tooLong)
        {
            tb.Background = Brushes.Red;
            tb.Foreground = Brushes.White;
        }
        else
        {
            tb.ClearValue(TemplatedControl.BackgroundProperty);
            tb.ClearValue(TemplatedControl.ForegroundProperty);
        }
    }

    private void dataGrid_credits_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit) return;

        if (e.Column == colText && e.EditingElement is TextBox tb)
        {
            string txt = tb.Text ?? "";
            if (txt.Length > 35)
            {
                // original: CellValidating (Cancel = true + message)
                e.Cancel = true;
                if (validating) return;
                validating = true;
                try { MessageBox.Show("A line of Text must not have more than 35 characters on it.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                finally { validating = false; }
                return;
            }
        }
        Status.ChangeMade();   // original: CellValueChanged
    }

    private void comboBox_type_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.RemovedItems.Count > 0) Status.ChangeMade();   // changed by the user (not the initial selection)
    }

    private void dataGrid_credits_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete && dataGrid_credits.SelectedItem is CreditsEntry) { DeleteSelected(); e.Handled = true; }
    }

    private void button_addLine_Click(object sender, RoutedEventArgs e)
    {
        if (!ApplyPendingChanges()) return;
        var entry = new CreditsEntry();
        rows.Add(entry);
        dataGrid_credits.SelectedItem = entry;
        dataGrid_credits.ScrollIntoView(entry, colText);
    }

    private void button_deleteLine_Click(object sender, RoutedEventArgs e) => DeleteSelected();

    private void DeleteSelected()
    {
        if (dataGrid_credits.SelectedItem is not CreditsEntry entry) return;
        dataGrid_credits.CancelEdit();
        int index = rows.IndexOf(entry);
        rows.Remove(entry);
        if (rows.Count > 0) dataGrid_credits.SelectedIndex = Math.Min(index, rows.Count - 1);
    }

    private void FormCredits_FormClosing(object sender, WindowClosingEventArgs e)
    {
        if (Status.UnsavedChanges && !CheckUnsaved())
        {
            e.Cancel = true;
            return;
        }
    }

    private void button_testCredits_Click(object sender, RoutedEventArgs e)
    {
        if (!ApplyPendingChanges()) return;
        SyncEntries();
        Test.Credits(LoadedCredits);
    }

    private void button_apply_Click(object sender, RoutedEventArgs e) => Save();
    #endregion

    #region Export Import
    private List<CreditsEntry> ParseTextFile(string fileName)
    {
        string file = File.ReadAllText(fileName);
        StringReader sr = new StringReader(file);

        List<CreditsEntry> entries = new();
        string line;
        while ((line = sr.ReadLine()) != null)
        {
            string[] items = line.Split(new[] { ' ' }, 2);

            byte type = Convert.ToByte(items[0], 16);
            string text = "";
            if (items.Length != 1) text = items[1];

            CreditsEntry entry = new CreditsEntry((CreditsEntryType)type, text);
            entries.Add(entry);
        }
        return entries;
    }

    private void statusButton_import_Click(object sender, RoutedEventArgs e)
    {
        string fileName = FileDialogs.OpenFile(this, "Import credits", "Text files (*.txt)|*.txt");
        if (fileName == null) return;

        try
        {
            var entries = ParseTextFile(fileName);

            dataGrid_credits.CancelEdit();
            rows.Clear();
            foreach (var et in entries) rows.Add(et);
        }
        catch
        {
            MessageBox.Show("Could not parse the credits file", "Parsing Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        Status.ChangeMade();
        Status.Save();
        Save();
    }

    private void statusButton_export_Click(object sender, RoutedEventArgs e)
    {
        string fileName = FileDialogs.SaveFile(this, "Export credits", "Text files (*.txt)|*.txt", "credits.txt");
        if (fileName == null) return;
        if (!ApplyPendingChanges()) return;

        StringBuilder sb = new StringBuilder();
        foreach (var entry in rows)
        {
            byte type = (byte)entry.Type;
            string text = entry.Text;
            string line = $"{type.ToString("X2")} {text}";
            sb.AppendLine(line);
        }

        File.WriteAllText(fileName, sb.ToString());
    }
    #endregion
}
