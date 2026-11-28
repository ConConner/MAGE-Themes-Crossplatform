using Avalonia.Controls;
using Avalonia.Platform.Storage;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace mage.UI;

/// <summary>
/// File / folder pickers on top of <c>TopLevel.StorageProvider</c>. Filters use the WinForms syntax
/// <c>"GBA ROM (*.gba)|*.gba|All files (*.*)|*.*"</c> (pairs of description|pattern, patterns separated by ';').
/// All methods return the local path (null if cancelled). <c>owner</c> may be null (active window is used).
/// <code>
/// string path = await FileDialogs.OpenFileAsync(this, "Open ROM", "GBA ROM (*.gba)|*.gba|All files (*.*)|*.*");
/// string path2 = FileDialogs.SaveFile(this, "Export", "PNG (*.png)|*.png", "image.png");   // blocks in a nested loop
/// </code>
/// </summary>
public static class FileDialogs
{
    /// <summary>What kind of picker a <see cref="TestHandler"/> call stands for.</summary>
    public enum PickKind { OpenFile, OpenFiles, SaveFile, Folder }

    /// <summary>
    /// Test hook (null in the real application): when set, every picker is answered by this callback instead of the native dialog
    /// (arguments: kind, title, filter; return the chosen path(s) or null / empty = cancelled). The headless test platform has no file picker.
    /// </summary>
    public static Func<PickKind, string, string, string[]> TestHandler { get; set; }

    private static string[] Handle(PickKind kind, string title, string filter) => TestHandler(kind, title, filter) ?? Array.Empty<string>();

    // ---- filter parser ------------------------------------------------------------------------

    /// <summary>Parses a WinForms filter string. "*.*" / "*" patterns become <see cref="FilePickerFileTypes.All"/>.</summary>
    public static IReadOnlyList<FilePickerFileType> ParseFilter(string filter)
    {
        var result = new List<FilePickerFileType>();
        if (string.IsNullOrWhiteSpace(filter)) return result;

        string[] parts = filter.Split('|');
        for (int i = 0; i + 1 < parts.Length; i += 2)
        {
            string description = parts[i].Trim();
            string[] patterns = parts[i + 1].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (patterns.Length == 0) continue;

            if (patterns.Any(p => p == "*.*" || p == "*"))
            {
                result.Add(new FilePickerFileType(description)
                {
                    Patterns = new[] { "*" },
                    MimeTypes = new[] { "*/*" },
                    AppleUniformTypeIdentifiers = new[] { "public.item" },
                });
                continue;
            }
            var type = new FilePickerFileType(description) { Patterns = patterns };
            // macOS: .app bundles are only selectable with their uniform type (the "app" extension alone greys them out)
            if (patterns.Any(p => p.Equals("*.app", StringComparison.OrdinalIgnoreCase)))
                type.AppleUniformTypeIdentifiers = new[] { "com.apple.application-bundle" };
            result.Add(type);
        }
        if (parts.Length == 1)   // lone pattern without description
            result.Add(new FilePickerFileType(parts[0].Trim()) { Patterns = new[] { parts[0].Trim() } });
        return result;
    }

    /// <summary>First extension of the first non-wildcard filter entry (e.g. ".gba"), or null.</summary>
    public static string DefaultExtension(string filter)
    {
        foreach (FilePickerFileType t in ParseFilter(filter))
            foreach (string p in t.Patterns ?? Array.Empty<string>())
                if (p.StartsWith("*.") && p.Length > 2 && p.IndexOf('*', 1) < 0 && p.IndexOf('?') < 0)
                    return p.Substring(1);
        return null;
    }

    // ---- async ----------------------------------------------------------------------------------

    public static async Task<string> OpenFileAsync(Window owner, string title, string filter = null, string initialDirectory = null)
    {
        if (TestHandler != null) return Handle(PickKind.OpenFile, title, filter).FirstOrDefault();
        var files = await PickOpenAsync(owner, title, filter, initialDirectory, false);
        return files.Length > 0 ? files[0] : null;
    }

    public static Task<string[]> OpenFilesAsync(Window owner, string title, string filter = null, string initialDirectory = null)
        => TestHandler != null ? Task.FromResult(Handle(PickKind.OpenFiles, title, filter)) : PickOpenAsync(owner, title, filter, initialDirectory, true);

    public static async Task<string> SaveFileAsync(Window owner, string title, string filter = null, string defaultName = null, string initialDirectory = null)
    {
        if (TestHandler != null) return Handle(PickKind.SaveFile, title, filter).FirstOrDefault();
        IStorageProvider sp = GetStorage(owner);
        if (sp == null) return null;
        var options = new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = defaultName,
            SuggestedStartLocation = await GetStartFolder(sp, initialDirectory),
            ShowOverwritePrompt = true,
        };
        var types = ParseFilter(filter);
        if (types.Count > 0) options.FileTypeChoices = types;
        string ext = DefaultExtension(filter);
        if (ext != null) options.DefaultExtension = ext.TrimStart('.');
        IStorageFile file = await sp.SaveFilePickerAsync(options);
        return file?.TryGetLocalPath();
    }

    public static async Task<string> PickFolderAsync(Window owner, string title, string initialDirectory = null)
    {
        if (TestHandler != null) return Handle(PickKind.Folder, title, null).FirstOrDefault();
        IStorageProvider sp = GetStorage(owner);
        if (sp == null) return null;
        var folders = await sp.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            SuggestedStartLocation = await GetStartFolder(sp, initialDirectory),
        });
        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
    }

    // ---- sync (nested dispatcher loop) -------------------------------------------------------------

    public static string OpenFile(Window owner, string title, string filter = null, string initialDirectory = null)
        => SyncHelper.Wait(OpenFileAsync(owner, title, filter, initialDirectory));

    public static string[] OpenFiles(Window owner, string title, string filter = null, string initialDirectory = null)
        => SyncHelper.Wait(OpenFilesAsync(owner, title, filter, initialDirectory));

    public static string SaveFile(Window owner, string title, string filter = null, string defaultName = null, string initialDirectory = null)
        => SyncHelper.Wait(SaveFileAsync(owner, title, filter, defaultName, initialDirectory));

    public static string PickFolder(Window owner, string title, string initialDirectory = null)
        => SyncHelper.Wait(PickFolderAsync(owner, title, initialDirectory));

    // ---- helpers ------------------------------------------------------------------------------------

    private static async Task<string[]> PickOpenAsync(Window owner, string title, string filter, string initialDirectory, bool multiple)
    {
        IStorageProvider sp = GetStorage(owner);
        if (sp == null) return Array.Empty<string>();
        var options = new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = multiple,
            SuggestedStartLocation = await GetStartFolder(sp, initialDirectory),
        };
        var types = ParseFilter(filter);
        if (types.Count > 0) options.FileTypeFilter = types;
        var files = await sp.OpenFilePickerAsync(options);
        return files.Select(f => TrimTrailingSeparator(f.TryGetLocalPath())).Where(p => p != null).ToArray();
    }

    /// <summary>
    /// macOS returns a picked .app bundle (a directory) as "/Applications/Mesen.app/": the trailing separator makes
    /// Path.GetFileName / GetExtension return "" (empty emulator name, ".app" not recognised).
    /// </summary>
    public static string TrimTrailingSeparator(string path)
    {
        if (string.IsNullOrEmpty(path)) return path;
        string trimmed = path.TrimEnd('/', '\\');
        return trimmed.Length == 0 || trimmed.EndsWith(':') ? path : trimmed;   // keep "/" and "C:\"
    }

    private static IStorageProvider GetStorage(Window owner)
    {
        owner = WindowManager.ResolveOwner(owner);
        return owner == null ? null : TopLevel.GetTopLevel(owner)?.StorageProvider;
    }

    private static async Task<IStorageFolder> GetStartFolder(IStorageProvider sp, string directory)
    {
        if (string.IsNullOrEmpty(directory)) return null;
        try { return await sp.TryGetFolderFromPathAsync(directory); }
        catch (Exception) { return null; }
    }
}
