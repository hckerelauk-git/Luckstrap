using System.Windows;
using System.Windows.Controls;

using Wpf.Ui.Controls.Interfaces;
using Wpf.Ui.Mvvm.Contracts;

using Bloxstrap.UI.Elements.Settings.Pages;

namespace Bloxstrap.UI.Elements.Settings
{
    /// <summary>
    /// 游戏 / 服务器 / 账号切换 / 好友单独一个窗口，设置窗口只管设置。
    /// 同一个实例反复用，切页不重建窗口。
    /// </summary>
    public partial class HubWindow : INavigationWindow
    {
        private static HubWindow? _instance;

        private string _pendingTag = "games";

        private bool _firstNavigated;

        public HubWindow()
        {
            InitializeComponent();

            // 好友是实验性功能，开关没打开就不给入口
            FriendsNavItem.Visibility = App.Settings.Prop.ShowFriends ? Visibility.Visible : Visibility.Collapsed;

            // 主窗口那边踩过一次：在 Loaded 里导航会和 Wpf.Ui 的切页动画抢时序，
            // 页面停在透明度 0，看起来就是右边一片空白。等内容画完再导航
            ContentRendered += (_, _) =>
            {
                if (_firstNavigated)
                    return;

                _firstNavigated = true;
                NavigateTo(_pendingTag);
            };
        }

        public static void Open(string tag)
        {
            if (_instance is null)
            {
                _instance = new HubWindow();
                _instance.Closed += (_, _) => _instance = null;
            }

            _instance._pendingTag = tag;

            if (_instance.IsLoaded)
                _instance.NavigateTo(tag);

            _instance.Show();
            _instance.Activate();
        }

        private void NavigateTo(string tag)
        {
            Type page = tag switch
            {
                "servers" => typeof(ServersHubPage),
                "accounts" => typeof(AccountsPage),
                "friends" => typeof(FriendsPage),
                _ => typeof(GamesHubPage)
            };

            RootNavigation.Navigate(page);
        }

        #region INavigationWindow methods

        public Frame GetFrame() => RootFrame;

        public INavigation GetNavigation() => RootNavigation;

        public bool Navigate(Type pageType) => RootNavigation.Navigate(pageType);

        public void SetPageService(IPageService pageService) => RootNavigation.PageService = pageService;

        public void ShowWindow() => Show();

        public void CloseWindow() => Close();

        #endregion INavigationWindow methods
    }
}
