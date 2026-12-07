using System.Windows.Media;

using Microsoft.Win32;

namespace Bloxstrap.Extensions
{
    public static class ThemeEx
    {
        public static Theme GetFinal(this Theme dialogTheme)
        {
            if (dialogTheme != Theme.Default)
                return dialogTheme;

            using var key = Registry.CurrentUser.OpenSubKey("SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize");

            if (key?.GetValue("AppsUseLightTheme") is int value && value == 0)
                return Theme.Dark;

            return Theme.Light;
        }

        /// <summary>把 "#RRGGBB" 解析成颜色。空串或格式不对都返回 false，调用方保持系统强调色</summary>
        public static bool TryParseAccent(string? hex, out Color color)
        {
            color = default;

            if (String.IsNullOrWhiteSpace(hex))
                return false;

            try
            {
                if (ColorConverter.ConvertFromString(hex) is Color parsed)
                {
                    color = parsed;
                    return true;
                }
            }
            catch
            {
                // 格式不对就当没设
            }

            return false;
        }
    }
}
