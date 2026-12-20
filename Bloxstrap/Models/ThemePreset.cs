using System.Windows.Media;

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

        // 主题选择卡片上的预览色。只是示意，不参与实际界面配色

        /// <summary>预览块的主背景</summary>
        public Brush PreviewBackground { get; set; } = Brushes.Transparent;

        /// <summary>预览块左侧模拟侧栏的颜色</summary>
        public Brush PreviewSurface { get; set; } = Brushes.Transparent;

        /// <summary>强调色圆点</summary>
        public Brush PreviewAccent { get; set; } = Brushes.Transparent;

        /// <summary>模拟文字条的颜色</summary>
        public Brush PreviewText { get; set; } = Brushes.Transparent;

        public bool Matches(Theme theme, string accent, string style)
            => Theme == theme
            && String.Equals(Accent, accent, StringComparison.OrdinalIgnoreCase)
            && String.Equals(Style, style, StringComparison.OrdinalIgnoreCase);
    }
}
