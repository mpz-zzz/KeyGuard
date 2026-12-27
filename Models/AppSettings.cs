using System.Windows.Input;

namespace KeyGuard.Models;

[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Control = 1,
    Alt = 2,
    Shift = 4
}

public sealed class AppSettings
{
    public bool LockKeyboard { get; set; } = true;
    public bool LockMouse { get; set; } = false;
    public bool AllowMouseMovement { get; set; } = true;
    public bool HideMouseCursor { get; set; } = false;
    public bool ShowBlackoutHint { get; set; } = true;

    public HotkeyModifiers HotkeyModifiers { get; set; } = HotkeyModifiers.Control | HotkeyModifiers.Alt;
    public Key HotkeyKey { get; set; } = Key.F;

    public HotkeyModifiers ScreenHotkeyModifiers { get; set; } = HotkeyModifiers.Control | HotkeyModifiers.Alt;
    public Key ScreenHotkeyKey { get; set; } = Key.B;

    public bool UnlockWithCtrlAltDel { get; set; } = true;
    public bool LockUserOnUnlock { get; set; } = false;

    public int CountdownSeconds { get; set; } = 3; // 0-25
    public int IdleLockMinutes { get; set; } = 0;  // 0-60

    public bool LockOnStartup { get; set; } = false;
    public bool StartWithWindows { get; set; } = false;

    public bool ShowToastPopup { get; set; } = true;
    public bool PlaySound { get; set; } = true;
    public bool HideTrayWhenLocked { get; set; } = false;
    public bool DoubleClickTrayToToggle { get; set; } = true;

    public string ThemeMode { get; set; } = "System"; // System | Light | Dark
    public string Language { get; set; } = "Auto";    // Auto | zh-CN | en-US

    public bool ShownMinimizeHint { get; set; } = false;

    public string FormatHotkey() => FormatCombo(HotkeyModifiers, HotkeyKey);
    public string FormatScreenHotkey() => FormatCombo(ScreenHotkeyModifiers, ScreenHotkeyKey);

    public static string FormatCombo(HotkeyModifiers modifiers, Key key)
    {
        var parts = new List<string>();
        if (modifiers.HasFlag(HotkeyModifiers.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        parts.Add(FormatKeyName(key));
        return string.Join(" + ", parts);
    }

    public static string FormatKeyName(Key key) => key switch
    {
        Key.D0 => "0",
        Key.D1 => "1",
        Key.D2 => "2",
        Key.D3 => "3",
        Key.D4 => "4",
        Key.D5 => "5",
        Key.D6 => "6",
        Key.D7 => "7",
        Key.D8 => "8",
        Key.D9 => "9",
        Key.OemTilde => "~",
        Key.OemMinus => "-",
        Key.OemPlus => "=",
        Key.OemOpenBrackets => "[",
        Key.OemCloseBrackets => "]",
        Key.OemBackslash or Key.OemPipe => "\\",
        Key.OemSemicolon => ";",
        Key.OemQuotes => "'",
        Key.OemComma => ",",
        Key.OemPeriod => ".",
        Key.OemQuestion => "/",
        _ => key.ToString()
    };

    public AppSettings Clone() => (AppSettings)MemberwiseClone();
}
