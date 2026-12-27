using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using KeyGuard.Models;
using Microsoft.Win32;

namespace KeyGuard.Services;

public sealed class SettingsService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "KeyGuard";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public string SettingsPath { get; }

    public SettingsService()
    {
        var baseDir = AppContext.BaseDirectory;
        var portablePath = Path.Combine(baseDir, "settings.json");

        if (CanWriteToDirectory(baseDir))
        {
            SettingsPath = portablePath;
        }
        else
        {
            var localDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "KeyGuard");
            Directory.CreateDirectory(localDir);
            SettingsPath = Path.Combine(localDir, "settings.json");
        }
    }

    public AppSettings Load()
    {
        AppSettings settings;
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            }
            else
            {
                settings = new AppSettings();
            }
        }
        catch
        {
            settings = new AppSettings();
        }

        // Clamp numeric bounds safely
        settings.CountdownSeconds = Math.Clamp(settings.CountdownSeconds, 0, 25);
        settings.IdleLockMinutes = Math.Clamp(settings.IdleLockMinutes, 0, 60);
        if (!settings.LockKeyboard && !settings.LockMouse)
        {
            settings.LockKeyboard = true;
        }
        if (settings.HotkeyModifiers == HotkeyModifiers.None)
        {
            settings.HotkeyModifiers = HotkeyModifiers.Control | HotkeyModifiers.Alt;
        }
        if (settings.ScreenHotkeyModifiers == HotkeyModifiers.None)
        {
            settings.ScreenHotkeyModifiers = HotkeyModifiers.Control | HotkeyModifiers.Alt;
        }

        // Reflect actual registry autostart state
        settings.StartWithWindows = IsAutoStartEnabled();
        return settings;
    }

    public void Save(AppSettings settings)
    {
        try
        {
            var dir = Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            var json = JsonSerializer.Serialize(settings, JsonOptions);
            var tmp = SettingsPath + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, SettingsPath, overwrite: true);
        }
        catch
        {
            // Ignore write errors gracefully
        }

        SetAutoStart(settings.StartWithWindows);
    }

    public static bool IsAutoStartEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            var val = key?.GetValue(RunValueName) as string;
            return !string.IsNullOrWhiteSpace(val);
        }
        catch
        {
            return false;
        }
    }

    public static void SetAutoStart(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
            if (key == null) return;

            if (enabled)
            {
                var exePath = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exePath))
                {
                    key.SetValue(RunValueName, $"\"{exePath}\" --tray");
                }
            }
            else
            {
                key.DeleteValue(RunValueName, throwOnMissingValue: false);
            }
        }
        catch
        {
            // Ignore registry permission errors gracefully
        }
    }

    private static bool CanWriteToDirectory(string dir)
    {
        try
        {
            var probe = Path.Combine(dir, $".write_test_{Guid.NewGuid():N}.tmp");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
