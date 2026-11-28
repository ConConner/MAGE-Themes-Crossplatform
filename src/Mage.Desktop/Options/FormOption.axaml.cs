using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.UI;
using System;
using System.Collections.Generic;

namespace mage.Options;

/// <summary>
/// Options / preferences dialog: a list of pages on the left, the selected <see cref="OptionsPage"/> on the right
/// (port of <c>mage/Options/FormOption.cs</c>). Pages come from <see cref="PageLists"/> (a fresh set per dialog); they are detached
/// from the dialog when it closes.
/// </summary>
public partial class FormOption : MageDialog
{
    private readonly List<OptionsPage> Pages;
    // original: listBox index == index in Pages (pages that RequiresProject without a project were skipped, which shifted the indices – kept
    // simple here: we map list index -> page index)
    private readonly List<int> listToPage = new();

    private int selectedPage = -1;
    private int SelectedPage
    {
        get => selectedPage;
        set
        {
            if (selectedPage == value) return;

            // "close" old page
            ClosePage(selectedPage);

            selectedPage = value;

            // detach the old page (it is a shared instance)
            contentHost.Content = null;
            statusHost.Content = null;
            statusStrip.IsVisible = false;

            if (value == -1) return;
            OptionsPage currentPage = Pages[value];

            contentHost.Content = currentPage.Page;
            if (currentPage.CustomStatusStrip != null)
            {
                // PORT-NOTE: the original always showed a (usually empty) StatusStrip; we only show it when a page supplies one
                statusHost.Content = currentPage.CustomStatusStrip;
                statusStrip.IsVisible = true;
            }

            bool enabled = !currentPage.RequiresROM || ROM.Stream != null;
            currentPage.Page.IsEnabled = enabled;
            panel_requiresRom.IsVisible = !enabled;

            if (currentPage.Page is IReloadablePage reloadablePage) reloadablePage.LoadPage();

            int listIndex = listToPage.IndexOf(value);
            if (listBox_pages.SelectedIndex != listIndex) listBox_pages.SelectedIndex = listIndex;
        }
    }

    private int GetPageIndex(string pagename) => Pages.FindIndex(p => p.Name == pagename);

    /// <summary>The page currently shown (null if none).</summary>
    public OptionsPage? CurrentPage => selectedPage >= 0 ? Pages[selectedPage] : null;

    public FormOption() : this("Options", new List<OptionsPage>()) { }

    public FormOption(string optionTitle, List<OptionsPage> pages, string pageName = "")
    {
        InitializeComponent();

        Pages = pages;
        Title = optionTitle;

        // Populate List
        var names = new List<string>();
        for (int i = 0; i < Pages.Count; i++)
        {
            OptionsPage page = Pages[i];
            if (page.RequiresProject && Version.project == Version.ProjectState.None) continue;
            names.Add(page.Name);
            listToPage.Add(i);
        }
        listBox_pages.ItemsSource = names;
        listBox_pages.SelectionChanged += listBox_Pages_SelectedIndexChanged;
        Closing += (_, _) => FormOption_FormClosing();
        SelectedPage = GetPageIndex(pageName);
    }

    private void listBox_Pages_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
    {
        int i = listBox_pages.SelectedIndex;
        SelectedPage = i >= 0 && i < listToPage.Count ? listToPage[i] : -1;
    }

    private void ClosePage(int pageId)
    {
        if (pageId < 0 || pageId >= Pages.Count) return;
        OptionsPage oldPage = Pages[pageId];
        if (oldPage.Page is IClosablePage closablePage) closablePage.ClosedPage();
    }

    private bool closed;
    private void FormOption_FormClosing()
    {
        if (closed) return;
        closed = true;
        ClosePage(selectedPage);
        // write the changed options to disk now instead of only when the main window closes
        (WindowManager.MainWindow as FormMain)?.SaveSettings();
        // detach shared page instances so they can be shown by the next dialog
        contentHost.Content = null;
        statusHost.Content = null;
    }
}
