using System;
using System.Collections.Specialized;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace mage.Properties;

/// <summary>
/// Cross-platform replacement of the generated WinForms user settings class (mage/Properties/Settings.settings).
/// Same property names / types / default values. Stored as JSON in
/// <c>%APPDATA%/MAGE-Themes/settings.json</c> (<see cref="Environment.SpecialFolder.ApplicationData"/>); the folder can be
/// redirected with the environment variable <c>MAGE_CONFIG_DIR</c> (used by tests). A missing or corrupt file yields the defaults.
/// </summary>
/// <remarks>
/// The StringCollection settings (recentFiles, updateCheckIgnoreVersions) default to null like in WinForms; String settings default to "".
/// </remarks>
public sealed class Settings
{
    // NOTE: must be declared before defaultInstance - static fields are initialised in textual order, and Load() ran with
    // jsonOptions == null (no StringCollectionConverter): as soon as recentFiles had an entry (after opening a ROM) the file could not
    // be read at the next start, MAGE silently used the defaults and overwrote the file with them.
    private static readonly JsonSerializerOptions jsonOptions = new()
    {
        WriteIndented = true,
        IncludeFields = false,
        Converters = { new StringCollectionConverter() },
    };

    private static Settings defaultInstance = Load();

    public static Settings Default => defaultInstance;

    /// <summary>Folder that contains settings.json.</summary>
    public static string ConfigDirectory
    {
        get
        {
            string overrideDir = Environment.GetEnvironmentVariable("MAGE_CONFIG_DIR");
            if (!string.IsNullOrEmpty(overrideDir)) return overrideDir;
            // macOS: ~/Library/Application Support (.NET's ApplicationData is the XDG ~/.config there, which some tools create owned by root)
            if (OperatingSystem.IsMacOS())
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "MAGE-Themes");
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MAGE-Themes");
        }
    }

    /// <summary>Where earlier builds stored the settings on macOS (read once if the new file does not exist yet).</summary>
    private static string LegacyMacSettingsFile
        => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MAGE-Themes", "settings.json");

    /// <summary>Why the settings file could not be read at the last load (null if it was read or did not exist).</summary>
    public static string LoadError { get; private set; }

    /// <summary>The error of the last failed <see cref="Save"/> (null after a successful one).</summary>
    [JsonIgnore]
    public string LastSaveError { get; private set; }

    /// <summary>
    /// Raised when <see cref="Save"/> fails (argument: settings file path and error). The desktop shows it once per session -
    /// a failing save used to be silent, so every change was lost at the next start without any hint.
    /// </summary>
    public static event Action<string> SaveFailed;

    public static string SettingsFilePath => Path.Combine(ConfigDirectory, "settings.json");

    public StringCollection recentFiles { get; set; }
    public bool viewBG0 { get; set; } = true;
    public bool viewBG1 { get; set; } = true;
    public bool viewBG2 { get; set; } = true;
    public bool viewBG3 { get; set; } = true;
    public bool viewSprites { get; set; } = true;
    public bool viewSpriteOutlines { get; set; } = true;
    public bool viewDoors { get; set; } = true;
    public bool viewScrolls { get; set; } = false;
    public bool viewScreenOutlines { get; set; } = false;
    public bool hexadecimal { get; set; } = true;
    public bool tooltips { get; set; } = false;
    public int zoom { get; set; } = 0;
    public bool viewClipCollision { get; set; } = false;
    public bool viewClipBreakable { get; set; } = false;
    public bool viewClipValues { get; set; } = false;
    public string emulatorPath { get; set; } = "";
    public string themes { get; set; } = "";
    public string selectedTheme { get; set; } = "";
    public string testRoomSRAM { get; set; } = "";
    public string soundPackPath { get; set; } = "";
    public string soundPackName { get; set; } = "default";
    public ushort bg3color { get; set; } = 0;
    public bool experimentalFeatures { get; set; } = false;
    public string config { get; set; } = "";
    public bool legacyEditors { get; set; } = false;
    public bool vibecodedFeatures { get; set; } = false;
    public string ZMglobalBookmarks { get; set; } = "";
    public bool UpgradeRequired { get; set; } = true;
    public StringCollection updateCheckIgnoreVersions { get; set; }
    public string MFglobalBookmarks { get; set; } = "";
    public string musiclistsPath { get; set; } = "";
    public string musiclistName { get; set; } = "";
    public string testRoomSramMF { get; set; } = "";

    /// <summary>Writes the settings to disk. Never throws (like ApplicationSettingsBase for user scope); a failure raises <see cref="SaveFailed"/>.</summary>
    public bool Save()
    {
        try
        {
            Directory.CreateDirectory(ConfigDirectory);
            string tmp = SettingsFilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, jsonOptions));
            File.Move(tmp, SettingsFilePath, true);
            LastSaveError = null;
            return true;
        }
        catch (Exception e)
        {
            LastSaveError = $"{SettingsFilePath}: {e.Message}";
            Console.Error.WriteLine("Could not save settings to " + LastSaveError);
            SaveFailed?.Invoke(LastSaveError);
            return false;
        }
    }

    /// <summary>Re-reads the settings from disk (missing/corrupt file -> defaults).</summary>
    public void Reload()
    {
        Settings fresh = Load();
        foreach (var prop in typeof(Settings).GetProperties())
        {
            if (prop.CanRead && prop.CanWrite && prop.GetCustomAttributes(typeof(JsonIgnoreAttribute), false).Length == 0)
                prop.SetValue(this, prop.GetValue(fresh));
        }
    }

    /// <summary>No-op: there are no previous application versions whose settings need to be migrated.</summary>
    public void Upgrade() { }

    private static Settings Load()
    {
        LoadError = null;
        try
        {
            string path = SettingsFilePath;
            if (!File.Exists(path) && OperatingSystem.IsMacOS() && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MAGE_CONFIG_DIR"))
                && File.Exists(LegacyMacSettingsFile))
                path = LegacyMacSettingsFile;
            if (File.Exists(path))
            {
                Settings s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), jsonOptions);
                if (s != null) return s;
            }
        }
        catch (Exception e)
        {
            // unreadable file -> defaults, but keep a copy: the next Save() would otherwise destroy it
            LoadError = $"{SettingsFilePath}: {e.Message}";
            try
            {
                string backup = Path.Combine(ConfigDirectory, "settings.unreadable.json");
                File.Copy(SettingsFilePath, backup, true);
                LoadError += $"\n\nA copy of the file was saved as {backup}.";
            }
            catch { /* best effort */ }
            Console.Error.WriteLine("Could not read settings: " + e);
        }
        return new Settings();
    }

    private sealed class StringCollectionConverter : JsonConverter<StringCollection>
    {
        public override StringCollection Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null) return null;
            string[] items = JsonSerializer.Deserialize<string[]>(ref reader, options);
            StringCollection result = new();
            if (items != null) result.AddRange(items);
            return result;
        }

        public override void Write(Utf8JsonWriter writer, StringCollection value, JsonSerializerOptions options)
        {
            writer.WriteStartArray();
            foreach (string item in value) writer.WriteStringValue(item);
            writer.WriteEndArray();
        }
    }
}
