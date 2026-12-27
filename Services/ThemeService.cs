using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using WpfApp = System.Windows.Application;
using WpfColor = System.Windows.Media.Color;

namespace KeyGuard.Services;

public static class ThemeService
{
    public static bool IsDark { get; private set; }

    public static bool DetectSystemDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false);
            if (key?.GetValue("AppsUseLightTheme") is int val)
            {
                return val == 0;
            }
        }
        catch { }
        return false;
    }

    public static void ApplyTheme(string mode, Window? window = null)
    {
        IsDark = mode switch
        {
            "Dark" => true,
            "Light" => false,
            _ => DetectSystemDark()
        };

        var res = WpfApp.Current.Resources;
        if (IsDark)
        {
            SetBrush(res, "WindowBg", "#0F1117");
            SetBrush(res, "SurfaceBg", "#171B24");
            SetBrush(res, "SurfaceHover", "#1E2430");
            SetBrush(res, "SurfaceSelected", "#1D2842");
            SetBrush(res, "BorderSubtle", "#272E3D");
            SetBrush(res, "BorderStrong", "#364056");
            SetBrush(res, "TextPrimary", "#F3F5F9");
            SetBrush(res, "TextSecondary", "#9AA5B8");
            SetBrush(res, "TextMuted", "#98A9BF");
            SetBrush(res, "AccentPrimary", "#2563EB");
            SetBrush(res, "AccentHover", "#1D4ED8");
            SetBrush(res, "AccentSoft", "#1E2A4A");
            SetBrush(res, "DangerPrimary", "#F43F5E");
            SetBrush(res, "DangerHover", "#FB7185");
            SetBrush(res, "DangerSoft", "#361822");
            SetBrush(res, "WarningPrimary", "#F59E0B");
            SetBrush(res, "WarningSoft", "#332610");
            SetBrush(res, "SuccessPrimary", "#10B981");
            SetBrush(res, "ChipBg", "#232938");
            SetBrush(res, "ToastBg", "#E6181C26");
            SetBrush(res, "ToastBorder", "#384259");
            SetBrush(res, "ToggleOffBg", "#333C4F");
            SetBrush(res, "SliderTrack", "#2D3548");
        }
        else
        {
            SetBrush(res, "WindowBg", "#F4F6FB");
            SetBrush(res, "SurfaceBg", "#FFFFFF");
            SetBrush(res, "SurfaceHover", "#F8FAFC");
            SetBrush(res, "SurfaceSelected", "#EFF6FF");
            SetBrush(res, "BorderSubtle", "#E2E8F0");
            SetBrush(res, "BorderStrong", "#CBD5E1");
            SetBrush(res, "TextPrimary", "#0F172A");
            SetBrush(res, "TextSecondary", "#475569");
            SetBrush(res, "TextMuted", "#64748B");
            SetBrush(res, "AccentPrimary", "#2563EB");
            SetBrush(res, "AccentHover", "#1D4ED8");
            SetBrush(res, "AccentSoft", "#EFF6FF");
            SetBrush(res, "DangerPrimary", "#E11D48");
            SetBrush(res, "DangerHover", "#BE123C");
            SetBrush(res, "DangerSoft", "#FFF1F2");
            SetBrush(res, "WarningPrimary", "#D97706");
            SetBrush(res, "WarningSoft", "#FFFBEB");
            SetBrush(res, "SuccessPrimary", "#15803D");
            SetBrush(res, "ChipBg", "#E8EEF6");
            SetBrush(res, "ToastBg", "#F2FFFFFF");
            SetBrush(res, "ToastBorder", "#DDE3EE");
            SetBrush(res, "ToggleOffBg", "#CBD5E1");
            SetBrush(res, "SliderTrack", "#DCE2EE");
        }

        if (window != null)
        {
            ApplyWindowChromeEffects(window);
        }
    }

    public static void ApplyWindowChromeEffects(Window window)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;

            int dark = IsDark ? 1 : 0;
            NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_USE_IMMUTABLE_DARK_MODE, ref dark, sizeof(int));

            int corner = NativeMethods.DWMWCP_ROUND;
            NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));
        }
        catch { }
    }

    private static void SetBrush(ResourceDictionary res, string key, string hex)
    {
        var color = (WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        res[key] = brush;
    }
}
