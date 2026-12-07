namespace Bloxstrap.Models
{
    /// <summary>
    /// 外观主题的预设组合：基础明暗 + 强调色。Accent 为空表示跟系统
    /// </summary>
    public class ThemePreset
    {
        public string Name { get; set; } = "";

        public Theme Theme { get; set; }

        public string Accent { get; set; } = "";

        /// <summary>UI/Style 下的配色文件名，空表示用默认的 Light/Dark</summary>
        public string Style { get; set; } = "";

        public bool Matches(Theme theme, string accent, string style)
            => Theme == theme
            && String.Equals(Accent, accent, StringComparison.OrdinalIgnoreCase)
            && String.Equals(Style, style, StringComparison.OrdinalIgnoreCase);
    }
}
