using System.Windows;

namespace Bloxstrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// 实验性功能。这里的开关默认全关，打开后才在侧边栏多出入口
    /// </summary>
    public partial class ExperimentalPage
    {
        public ExperimentalPage()
        {
            InitializeComponent();
            DataContext = this;
        }

        /// <summary>
        /// OptionControl 的 Content 里不能写 x:Name，只能走绑定
        /// </summary>
        public bool? ShowFriends
        {
            get => App.Settings.Prop.ShowFriends;
            set
            {
                bool next = value == true;

                if (App.Settings.Prop.ShowFriends == next)
                    return;

                App.Settings.Prop.ShowFriends = next;
                App.Settings.Save();

                // 主窗口的侧边栏跟着变，不用重开设置窗口
                (Window.GetWindow(this) as MainWindow)?.RefreshFriendNav();
            }
        }
    }
}
