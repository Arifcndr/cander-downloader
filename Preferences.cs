using Microsoft.Win32;
using System.IO;
using System.Text.Json;

namespace com.canderlabs.core;

internal sealed class Preferences
{
    public string DownloadFolder { get; set; } = DefaultFolder;
    public bool AskFolderEachTime { get; set; }
    public string HotkeyModifier { get; set; } = "Alt";
    public string HotkeyKey { get; set; } = "Z";
    public bool Animation { get; set; } = true;
    public bool Clipboard { get; set; } = true;
    public bool Notifications { get; set; } = true;
    public bool Audio { get; set; }
    public int AudioFormat { get; set; }
    public int AudioQuality { get; set; }
    public int VideoFormat { get; set; }
    public int VideoQuality { get; set; }

    static string DefaultFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CanderDownloader", "cander_config.json");
    public static Preferences Read()
    {
        try
        {
            var path = File.Exists(FilePath) ? FilePath : Path.Combine(AppContext.BaseDirectory, "cander_config.json");
            var prefs = File.Exists(path) ? JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path)) ?? new() : new Preferences();
            if (!Directory.Exists(prefs.DownloadFolder)) prefs.DownloadFolder = DefaultFolder;
            return prefs;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath + ".tmp", JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(FilePath + ".tmp", FilePath, true);
    }

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name = "com.canderlabs.downloader";
    public static bool StartsWithWindows()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(Name) != null;
    }
    public static void SetStartup(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue(Name, $"\"{Environment.ProcessPath}\" --silent");
        else key.DeleteValue(Name, false);
    }
}
