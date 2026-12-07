using System.Windows;

namespace Bloxstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// 实验性功能。这里的开关默认全关，打开后才在侧边栏多出入口
    /// </summary>
    public partial class ExperimentalPage
    {
        private bool _ready;

        public ExperimentalPage()
        {
            InitializeComponent();

            // 先写值再放开事件，初始化那一次不算用户操作
            FriendsToggle.IsChecked = App.Settings.Prop.ShowFriends;

            _ready = true;
        }

        private void OnFriendsChanged(object sender, RoutedEventArgs e)
        {
            if (!_ready)
                return;

            App.Settings.Prop.ShowFriends = FriendsToggle.IsChecked == true;
            App.Settings.Save();

            // 主窗口的侧边栏跟着变，不用重开设置窗口
            (Window.GetWindow(this) as MainWindow)?.RefreshFriendNav();
        }
    }
}
