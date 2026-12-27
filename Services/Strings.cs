using System.Globalization;

namespace KeyGuard.Services;

public static class Strings
{
    public static bool IsChinese { get; private set; } =
        CultureInfo.CurrentUICulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase);

    public static void ApplyLanguage(string mode)
    {
        IsChinese = mode switch
        {
            "zh-CN" => true,
            "en-US" => false,
            _ => CultureInfo.CurrentUICulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
        };
    }

    public static string T(string zh, string en) => IsChinese ? zh : en;
}
