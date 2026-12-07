using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using Wpf.Ui.Mvvm.Contracts;
using Wpf.Ui.Mvvm.Services;


namespace Bloxstrap.UI.Elements.Base
{
    public abstract class WpfUiWindow : UiWindow
    {
        private readonly IThemeService _themeService = new ThemeService();

        public WpfUiWindow()
        {
            ApplyTheme();
        }

        public void ApplyTheme()
        {
            const int customThemeIndex = 2; // index for CustomTheme merged dictionary

            _themeService.SetTheme(App.Settings.Prop.Theme.GetFinal() == Enums.Theme.Dark ? ThemeType.Dark : ThemeType.Light);
            _themeService.SetSystemAccent();

            // 预设主题自带强调色，覆盖系统那份。空着就保持系统色
            if (ThemeEx.TryParseAccent(App.Settings.Prop.AccentColor, out Color accent))
                _themeService.SetAccent(accent);

            // there doesn't seem to be a way to query the name for merged dictionaries
            // 预设主题有自己的配色文件，没有就用基础明暗那两份
            string baseStyle = App.Settings.Prop.Theme.GetFinal() == Enums.Theme.Dark ? "Dark" : "Light";
            string styleName = String.IsNullOrEmpty(App.Settings.Prop.ThemeStyle) ? baseStyle : App.Settings.Prop.ThemeStyle;

            Application.Current.Resources.MergedDictionaries[customThemeIndex] =
                LoadStyle(styleName) ?? LoadStyle(baseStyle) ?? new ResourceDictionary();

#if QA_BUILD
            this.BorderBrush = System.Windows.Media.Brushes.Red;
            this.BorderThickness = new Thickness(4);
#endif
        }

        /// <summary>配置文件里的名字对不上时返回 null，交给调用方回退</summary>
        private static ResourceDictionary? LoadStyle(string name)
        {
            try
            {
                return new ResourceDictionary { Source = new Uri($"pack://application:,,,/UI/Style/{name}.xaml") };
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine("WpfUiWindow::LoadStyle", $"{name}.xaml 加载失败：{ex.Message}");
                return null;
            }
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            if (App.Settings.Prop.WPFSoftwareRender || App.LaunchSettings.NoGPUFlag.Active)
            {
                if (PresentationSource.FromVisual(this) is HwndSource hwndSource)
                    hwndSource.CompositionTarget.RenderMode = RenderMode.SoftwareOnly;
            }

            base.OnSourceInitialized(e);
        }
    }
}
