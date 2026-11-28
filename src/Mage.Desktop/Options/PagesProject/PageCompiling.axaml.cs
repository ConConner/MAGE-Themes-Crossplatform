using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.UI;
using System.Threading.Tasks;

namespace mage.Options.Pages;

public partial class PageCompiling : UserControl, IReloadablePage
{
    private bool init = false;
    /// <summary>Test hook: replaces the file dialog.</summary>
    public Func<string> OpenFileOverride { get; set; }

    public PageCompiling()
    {
        InitializeComponent();
        checkBox_enableCompilation.IsCheckedChanged += checkBox_enableCompilation_CheckedChanged;
        textBox_scriptPath.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) textBox_scriptPath_TextChanged(); };
        button_selectScriptPath.Click += button_selectScriptPath_Click;
        chb_ignoreErrors.IsCheckedChanged += chb_ignoreErrors_CheckedChanged;
    }

    public void LoadPage()
    {
        init = true;
        checkBox_enableCompilation.IsChecked = Version.ProjectConfig.EnableProjectCompilation;
        group_compilationSettings.IsEnabled = Version.ProjectConfig.EnableProjectCompilation;
        textBox_scriptPath.Text = Version.ProjectConfig.CompilationScriptPath;
        chb_ignoreErrors.IsChecked = Version.ProjectConfig.CompilationIgnoreErrors;
        init = false;
    }

    private void checkBox_enableCompilation_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (init) return;
        bool enabled = checkBox_enableCompilation.IsChecked == true;
        group_compilationSettings.IsEnabled = enabled;
        Version.ProjectConfig.EnableProjectCompilation = enabled;
        FormMain.Instance?.UpdateCompilationButton();
    }

    private void textBox_scriptPath_TextChanged()
    {
        if (init) return;
        Version.ProjectConfig.CompilationScriptPath = textBox_scriptPath.Text ?? "";
    }

    private async void button_selectScriptPath_Click(object sender, RoutedEventArgs e)
    {
        string file = OpenFileOverride != null ? OpenFileOverride() : await FileDialogs.OpenFileAsync(OptionsUtil.OwnerOf(this), "Select compilation script",
            "Scripts|*.bat;*.ps1;*.sh|All Files|*.*");
        if (file == null) return;
        textBox_scriptPath.Text = file;
    }

    private void chb_ignoreErrors_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (init) return;
        Version.ProjectConfig.CompilationIgnoreErrors = chb_ignoreErrors.IsChecked == true;
    }
}
