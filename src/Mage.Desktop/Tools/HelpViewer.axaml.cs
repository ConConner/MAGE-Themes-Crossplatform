using Avalonia.Controls;
using Avalonia.Interactivity;
using mage.Platform;
using mage.Theming;
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;

namespace mage.Tools;

/// <summary>
/// Help window. Avalonia has no web browser control: the embedded HTML documents (Core resources <c>mage.Docs.*</c>, themed with the
/// current project theme like the original did) are written to a cache folder and opened in the system default browser.
/// Links between the documents and anchors (<c>technical.html#graphics-format</c>) work because all documents live in the same folder.
/// </summary>
public partial class HelpViewer : Window
{
    private static class DocFiles
    {
        public static string HelpDoc => "doc.html";
        public static string TechnicalDoc => "technical.html";
        public static string LegacyDoc => "legacy.html";
    }

    private static readonly string[] AllDocs = { DocFiles.HelpDoc, DocFiles.TechnicalDoc, DocFiles.LegacyDoc };

    /// <summary>Folder the documents are extracted to (default: <c>&lt;LocalApplicationData&gt;/MAGE-Themes/help</c>). Tests redirect it.</summary>
    public static string CacheDirectory { get; set; }

    /// <summary>Test hook: replaces the launch of the system browser (receives the <c>file://</c> URL; return true when handled).</summary>
    public static Func<string, bool> LaunchOverride { get; set; }

    /// <summary>The theme used for the documents (the project theme; the standard theme when none was set yet)</summary>
    public static ColorTheme CurrentTheme => ThemeSwitcher.ProjectTheme ?? ThemeSwitcher.StandardTheme;

    /// <summary>The URL that was opened last (file URL incl. fragment)</summary>
    public string LastUrl { get; private set; }

    /// <summary>Only for the XAML runtime loader / previewer.</summary>
    public HelpViewer() : this(null, null) { }

    public HelpViewer(string page = null, string fragment = null)
    {
        InitializeComponent();

        label_status.Text = "Documents are extracted to: " + GetCacheDirectory();

        LoadPage(page ?? DocFiles.HelpDoc, fragment);
    }

    private static string GetCacheDirectory()
    {
        if (!string.IsNullOrEmpty(CacheDirectory)) return CacheDirectory;
        string baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(baseDir)) baseDir = Path.GetTempPath();
        return Path.Combine(baseDir, "MAGE-Themes", "help");
    }

    /// <summary>
    /// Writes all embedded documents (with the theme CSS injected) to the cache folder and returns the folder.
    /// </summary>
    public static string ExtractDocs()
    {
        string dir = GetCacheDirectory();
        Directory.CreateDirectory(dir);
        string css = GetCustomCSS(CurrentTheme);
        foreach (string file in AllDocs)
        {
            string html = LoadHtml(file).Replace("</head>", css + "</head>");
            File.WriteAllText(Path.Combine(dir, file), html, new System.Text.UTF8Encoding(false));
        }
        return dir;
    }

    /// <summary>Extracts the documents and returns the <c>file://</c> URL of a page (+ anchor)</summary>
    public static string GetPageUrl(string page, string fragment = null)
    {
        string name = Path.GetFileName(page ?? DocFiles.HelpDoc);
        if (Array.IndexOf(AllDocs, name) < 0) name = DocFiles.HelpDoc;
        string path = Path.Combine(ExtractDocs(), name);
        string url = new Uri(path).AbsoluteUri;
        if (!string.IsNullOrEmpty(fragment)) url += "#" + Uri.EscapeDataString(fragment.TrimStart('#'));
        return url;
    }

    private void LoadPage(string page, string fragment = null)
    {
        try
        {
            LastUrl = GetPageUrl(page, fragment);
            if (!OpenInBrowser(LastUrl))
            {
                MessageBox.Show("The help could not be opened in a web browser.\n\nYou can open it manually:\n" + LastUrl,
                    "Help", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show("The help could not be opened.\n\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>Opens an URL in the system default browser (Windows shell, macOS <c>open</c>, Linux <c>xdg-open</c>)</summary>
    public static bool OpenInBrowser(string url)
    {
        if (LaunchOverride != null) return LaunchOverride(url);

        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            return true;
        }
        catch
        {
            // fall through to the platform tools
        }

        try
        {
            string tool = OperatingSystem.IsMacOS() ? "open" : "xdg-open";
            ProcessStartInfo psi = new ProcessStartInfo(tool) { UseShellExecute = false };
            psi.ArgumentList.Add(url);
            Process.Start(psi);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string LoadHtml(string file)
    {
        return FormMain.LoadAssemblyResourceAsString($"mage.Docs.{file}");
    }

    private static string GetCustomCSS(ColorTheme theme)
    {
        Color textColor = theme.TextColor;
        Color textColorLink = theme.AccentColor;
        Color bgColor = theme.BackgroundColor;
        Color bgColorContent = ColorOperations.ShiftLightness(theme.BackgroundColor, -0.02f);
        Color accentColor = theme.AccentColor;

        // Adjust accent colors based on theme type
        Color accentDark = theme.IsDarkTheme
            ? ColorOperations.ShiftLightness(accentColor, -0.3f)
            : ColorOperations.ShiftLightness(accentColor, 0.3f);

        Color accentColorSecondary = ColorOperations.ShiftHue(theme.AccentColor, 30f);
        Color accentDarkSecondary = theme.IsDarkTheme
            ? ColorOperations.ShiftLightness(accentColorSecondary, -0.3f)
            : ColorOperations.ShiftLightness(accentColorSecondary, 0.3f);

        Color tableColorBorder = theme.IsDarkTheme
            ? ColorOperations.ShiftLightness(theme.BackgroundColor, 0.15f)
            : ColorOperations.ShiftLightness(theme.BackgroundColor, -0.10f);

        // Contrast-aware text colors for headers
        Color accentText = theme.GetContrastingColor(accentDark);

        return $@"
		<style>
			body {{
				color: {textColor.ToHexString()};
				background-color: {bgColor.ToHexString()};
				display:block;
				border:0;
				margin:16px;
				padding:0px;
				font-family:verdana, sans-serif;
			}}
			.content {{
				background-color:{bgColorContent.ToHexString()};
				padding:10px;
				padding-top:16px;
				width:94%;
				margin-left:auto;
				margin-right:auto;
			}}
			a {{
				color: {textColorLink.ToHexString()}
			}}

			h2 {{
				background-color:{accentDark.ToHexString()};
				border-top:3px solid {accentColor.ToHexString()};
				color:{accentText.ToHexString()};
				margin-top:40px;
				padding:8px;
		
			}}
			h3 {{
				background-color:{accentDarkSecondary.ToHexString()};
				border-top:1px solid {accentColorSecondary.ToHexString()};
				color:{accentText.ToHexString()};
				margin-top:40px;
				margin-left:0px;
				padding:4px;
			}}

			table, th, td {{
				background-color: {bgColor.ToHexString()};
				border:1px solid {tableColorBorder.ToHexString()};
				padding:0.2em;
			}}

			th {{
				background-color:{bgColorContent.ToHexString()};
				padding-left:1em;
				padding-right:1em;
			}}
		</style>";
    }

    private void mAGEHelpToolStripMenuItem_Click(object sender, RoutedEventArgs e) => LoadPage(DocFiles.HelpDoc);

    private void technicalInformationToolStripMenuItem_Click(object sender, RoutedEventArgs e) => LoadPage(DocFiles.TechnicalDoc);

    private void legacyEditorsToolStripMenuItem_Click(object sender, RoutedEventArgs e) => LoadPage(DocFiles.LegacyDoc);
}
