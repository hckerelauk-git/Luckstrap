using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

using Wpf.Ui.Controls.Interfaces;
using Wpf.Ui.Mvvm.Contracts;

using Bloxstrap.Integrations;
using Bloxstrap.UI.Elements.Settings.Pages;
using Bloxstrap.UI.ViewModels.Settings;

namespace Bloxstrap.UI.Elements.Settings
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : INavigationWindow
    {
        private Models.Persistable.WindowState _state => App.State.Prop.SettingsWindow;

        // ── 设置页外壳（搜索 / 脏状态 / 快捷键）的状态 ────────────────

        /// <summary>打开窗口时的设置快照，用来判断有没有未保存的更改</summary>
        private string _savedSnapshot = "";

        private readonly DispatcherTimer _dirtyTimer = new() { Interval = TimeSpan.FromMilliseconds(800) };

        private readonly List<Wpf.Ui.Controls.NavigationItem> _navItems = new();

        private readonly Dictionary<Wpf.Ui.Controls.NavigationItem, Visibility> _defaultNavVisibility = new();

        public MainWindow(bool showAlreadyRunningWarning)
        {
            var viewModel = new MainWindowViewModel();

            viewModel.RequestSaveNoticeEvent += (_, _) =>
            {
                SettingsSavedSnackbar.Show();
                MarkSaved();
            };
            viewModel.RequestCloseWindowEvent += (_, _) => Close();

            DataContext = viewModel;

            InitializeComponent();

            App.Logger.WriteLine("MainWindow", "Initializing settings window");

#if DEBUG // easier access
            EditorWarningNavItem.Visibility = Visibility.Visible;
#endif

            if (showAlreadyRunningWarning)
                ShowAlreadyRunningSnackbar();

            LoadState();

            // 收集导航项和默认可见性，搜索过滤完之后要能还原回去
            foreach (var item in RootNavigation.Items.Concat(RootNavigation.Footer).OfType<Wpf.Ui.Controls.NavigationItem>())
            {
                _navItems.Add(item);
                _defaultNavVisibility[item] = item.Visibility;
            }

            BuildSettingIndex();

            // 设置是直接改 App.Settings.Prop 的，没有变更通知。这里记一份序列化快照，
            // 定时比一下就知道有没有改过 —— Save 按钮和关闭提示都靠它
            _savedSnapshot = CaptureSettingsSnapshot();
            RefreshDirtyState();

            _dirtyTimer.Tick += (_, _) => RefreshDirtyState();
            _dirtyTimer.Start();

            PreviewKeyDown += MainWindow_PreviewKeyDown;

            // 右上角账号卡要读登录态再打网络请求，异步做，别卡窗口
            Loaded += (_, _) =>
            {
                RefreshFriendNav();
                LoadCurrentAccount();
            };

            // 默认页放在窗口画出来之后再导航。
            // 在 Loaded 里导航会和 Wpf.Ui 的切页动画抢时序，页面停在透明度 0，右边一片空白
            ContentRendered += (_, _) => RootNavigation.Navigate(typeof(IntegrationsPage));

            // 切号后刷新
            Activated += (_, _) =>
            {
                string? blob = SafeReadBlob();

                if (blob != _shownBlob)
                    LoadCurrentAccount();
            };
        }

        // ── 未保存状态 ────────────────────────────────────────────────

        /// <summary>
        /// 当前所有「点了保存才会落盘」的东西：设置、状态、FastFlags、待执行任务数
        /// </summary>
        private static string CaptureSettingsSnapshot()
        {
            try
            {
                var state = new
                {
                    Settings = App.Settings.Prop,
                    State = App.State.Prop,
                    FastFlags = App.FastFlags.Prop,
                    PendingTasks = App.PendingSettingTasks.Count
                };

                return JsonSerializer.Serialize(state);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine("MainWindow::CaptureSettingsSnapshot", $"Failed to capture snapshot: {ex.Message}");
                return "";
            }
        }

        private bool _isDirty;

        private void RefreshDirtyState()
        {
            string current = CaptureSettingsSnapshot();
            bool dirty = current != _savedSnapshot;

            _isDirty = dirty;

            UnsavedIndicator.Visibility = dirty ? Visibility.Visible : Visibility.Collapsed;

            // 没改动的时候 Save 按钮是灰的；改了才亮起来。窗口刚打开时靠这里把按钮置灰
            SaveButton.IsEnabled = dirty;
        }

        /// <summary>保存成功后调用：重新记快照，把脏状态清掉</summary>
        private void MarkSaved()
        {
            _savedSnapshot = CaptureSettingsSnapshot();
            RefreshDirtyState();
        }

        // ── 导航搜索 ──────────────────────────────────────────────────

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
            => ApplySearch(SearchBox.Text);

        private void SearchBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                SearchBox.Text = "";
                e.Handled = true;
                return;
            }

            if (e.Key != Key.Enter || String.IsNullOrWhiteSpace(SearchBox.Text))
                return;

            // 回车跳第一个结果（页面在前，设置项在后）
            if (_resultTags.Count > 0)
            {
                SelectSearchResult(_resultTags[0]);
                e.Handled = true;
            }
        }

        // 搜索关键词：导航项标题 / Tag / 类名之外，再按页面内容补同义词。
        // 不然搜「更新」「崩溃」「帧率」这类设置项名词一个页面都匹配不到（它们藏在页面内容里，不在标题里）
        private static readonly Dictionary<string, string[]> SearchKeywords = new()
        {
            ["bloxstrap"] = new[] { "更新", "update", "检查更新", "崩溃", "crash", "报告", "诊断", "版本", "日志" },
            ["integrations"] = new[] { "集成", "discord", "rpc", "状态", "服务器位置", "活动", "账号", "cookie" },
            ["bootstrapper"] = new[] { "启动", "多开", "后台更新", "退出", "确认", "快捷方式", "行为" },
            ["games"] = new[] { "游戏", "最近玩过", "收藏", "历史", "最近" },
            ["servers"] = new[] { "服务器", "历史", "地区", "延迟", "ping" },
            ["accounts"] = new[] { "账号", "切换", "登录", "cookie" },
            ["friends"] = new[] { "好友", "在线", "游戏中", "加入" },
            ["mods"] = new[] { "模组", "光标", "字体", "声音", "材质" },
            ["fastflags"] = new[] { "fastflags", "fflag", "帧率", "fps", "画质", "渲染", "性能", "延迟" },
            ["ffprofiles"] = new[] { "预设", "配置", "profile" },
            ["tools"] = new[] { "工具", "清理", "缓存", "日志", "安装", "卸载" },
            ["appearance"] = new[] { "外观", "主题", "颜色", "语言", "图标", "风格", "个性化" },
            ["fastflageditor"] = new[] { "fastflags", "编辑", "高级" },
        };

        private static bool NavItemMatches(Wpf.Ui.Controls.NavigationItem item, string query)
        {
            string title = item.Content?.ToString() ?? "";

            if (title.Contains(query, StringComparison.CurrentCultureIgnoreCase))
                return true;

            // XAML 里写的是 FrameworkElement.Tag（如 Tag="bloxstrap"）。
            // Wpf.Ui 自己的 PageTag 只在 Content 是字符串时才自动填，这里一直是空串，不能只看它
            string tag = !String.IsNullOrEmpty(item.PageTag) ? item.PageTag : item.Tag?.ToString() ?? "";

            if (tag.Contains(query, StringComparison.OrdinalIgnoreCase))
                return true;

            if ((item.PageType?.Name ?? "").Contains(query, StringComparison.OrdinalIgnoreCase))
                return true;

            if (!String.IsNullOrEmpty(tag) && SearchKeywords.TryGetValue(tag, out string[]? words))
            {
                foreach (string word in words)
                {
                    if (word.Contains(query, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }

            return false;
        }

        // ── 设置项索引：搜到页面里的具体设置项时列进结果，点一下跳到所在页面 ──

        /// <summary>设置项标题 → 所在页面 tag。文案取资源类，跟随当前语言</summary>
        private readonly List<(string PageTag, string Text)> _settingIndex = new();

        /// <summary>当前结果列表每一项对应的页面 tag（顺序一致），回车跳第一个</summary>
        private readonly List<string> _resultTags = new();

        private void BuildSettingIndex()
        {
            void Add(string tag, string text)
            {
                if (!String.IsNullOrWhiteSpace(text))
                    _settingIndex.Add((tag, text));
            }

            // Luckstrap 页
            Add("bloxstrap", Strings.Menu_Bloxstrap_CheckNow_Title);
            Add("bloxstrap", Strings.Menu_Bloxstrap_CrashReports_Title);
            Add("bloxstrap", Strings.Menu_Bloxstrap_ExportData_Title);
            Add("bloxstrap", Strings.Menu_Bloxstrap_Version_Title);
            Add("bloxstrap", Strings.Menu_Behaviour_AutoUpdate_Title);
            Add("bloxstrap", Strings.Menu_Behaviour_ProcessPriority_Title);
            Add("bloxstrap", Strings.Menu_Behaviour_ShowFriends_Title);

            // 启动器页
            Add("bootstrapper", Strings.Menu_Behaviour_BackgroundUpdates_Title);
            Add("bootstrapper", Strings.Menu_Behaviour_ForceRobloxReinstall_Title);
            Add("bootstrapper", Strings.Menu_Behaviour_ConfirmLaunches_Title);
            Add("bootstrapper", Strings.Menu_Behaviour_ForceRobloxLanguage_Title);

            // 附属功能页
            Add("integrations", Strings.Menu_Integrations_EnableActivityTracking_Title);
            Add("integrations", Strings.Menu_Integrations_ShowGameActivity_Title);
            Add("integrations", Strings.Menu_Integrations_QueryServerLocation_Title);
            Add("integrations", Strings.Menu_Integrations_ShowAccountOnProfile_Title);
            Add("integrations", Strings.Menu_Integrations_BrowserLaunch_Title);
            Add("integrations", Strings.Menu_Integrations_DesktopApp_Title);
            Add("integrations", Strings.Menu_Integrations_AllowActivityJoining_Title);

            // FFlags 页
            Add("fastflags", Strings.Menu_FastFlags_Presets_FPSLimit_Title);
            Add("fastflags", Strings.Menu_FastFlags_Presets_LightingTechnology_Title);
            Add("fastflags", Strings.Menu_FastFlags_Presets_RenderingMode_Title);
            Add("fastflags", Strings.Menu_FastFlags_Presets_TextureQuality_Title);
            Add("fastflags", Strings.Menu_FastFlags_Presets_MSAA_Title);
            Add("fastflags", Strings.Menu_FastFlags_Presets_DisablePostFX_Title);
            Add("fastflags", Strings.Menu_FastFlags_Presets_DisablePlayerShadows_Title);
            Add("fastflags", Strings.Menu_FastFlags_ManagerEnabled_Title);
            Add("fastflags", Strings.Menu_FastFlags_Reset_Title);

            // 个性化页
            Add("appearance", Strings.Menu_Appearance_Language_Title);
            Add("appearance", Strings.Menu_Appearance_Global_Theme_Title);
            Add("appearance", Strings.Menu_Appearance_Style_Title);
            Add("appearance", Strings.Menu_Appearance_Icon_Title);
            Add("appearance", Strings.Menu_Appearance_Customisation_Title);
            Add("appearance", Strings.Menu_Appearance_CustomisationIcon_Title);

            // 模组页
            Add("mods", Strings.Menu_Mods_Presets_MouseCursor_Title);
            Add("mods", Strings.Menu_Mods_Misc_CustomFont_Title);
            Add("mods", Strings.Menu_Mods_Presets_OldCharacterSounds_Title);
            Add("mods", Strings.Menu_Mods_Presets_OldDeathSound_Title);
            Add("mods", Strings.Menu_Mods_Misc_CompatibilitySettings_Title);
            Add("mods", Strings.Menu_Mods_Presets_EmojiType_Title);
            Add("mods", Strings.Menu_Mods_OpenModsFolder_Title);
        }

        private void ApplySearch(string? text)
        {
            string query = (text ?? "").Trim();

            SearchResultsList.Items.Clear();
            _resultTags.Clear();

            if (query.Length == 0)
            {
                // 清空搜索：还原导航
                foreach (var item in _navItems)
                {
                    var def = _defaultNavVisibility.TryGetValue(item, out Visibility d) ? d : Visibility.Collapsed;
                    item.Visibility = item == FriendsNavItem
                        ? (App.Settings.Prop.ShowFriends ? Visibility.Visible : Visibility.Collapsed)
                        : def;
                }

                SearchNoResults.Visibility = Visibility.Collapsed;
                SearchResultsList.Visibility = Visibility.Collapsed;
                RootNavigation.Visibility = Visibility.Visible;
                return;
            }

            // 匹配的页面：标题 / tag / 类名 / 关键词表
            var pages = _navItems.Where(item =>
                item.PageType is not null &&
                IsNavItemAvailable(item) &&
                NavItemMatches(item, query)).ToList();

            // 匹配的设置项：设置项标题包含搜索词
            var settings = _settingIndex
                .Where(x => x.Text.Contains(query, StringComparison.CurrentCultureIgnoreCase))
                .GroupBy(x => x.PageTag + "|" + x.Text)
                .Select(g => g.First())
                .ToList();

            foreach (var item in pages)
                AddSearchResult(item.Content?.ToString() ?? "", "", TagOf(item));

            foreach (var setting in settings)
            {
                var owner = _navItems.FirstOrDefault(x => String.Equals(TagOf(x), setting.PageTag, StringComparison.OrdinalIgnoreCase));
                AddSearchResult(setting.Text, owner?.Content?.ToString() ?? "", setting.PageTag);
            }

            bool any = SearchResultsList.Items.Count > 0;

            // 搜索时导航让位给结果列表，清空后恢复
            RootNavigation.Visibility = Visibility.Collapsed;
            SearchResultsList.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
            SearchNoResults.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
        }

        private static string TagOf(Wpf.Ui.Controls.NavigationItem item)
            => !String.IsNullOrEmpty(item.PageTag) ? item.PageTag : item.Tag?.ToString() ?? "";

        /// <summary>搜索时只列本来就该出现的页面：隐藏的编辑器页、好友开关关掉的项都不能被搜出来</summary>
        private bool IsNavItemAvailable(Wpf.Ui.Controls.NavigationItem item)
            => item == FriendsNavItem
                ? App.Settings.Prop.ShowFriends
                : _defaultNavVisibility.TryGetValue(item, out Visibility def) && def == Visibility.Visible;

        private void AddSearchResult(string title, string subtitle, string tag)
        {
            if (String.IsNullOrEmpty(tag) || String.IsNullOrEmpty(title))
                return;

            _resultTags.Add(tag);

            var content = new StackPanel();

            content.Children.Add(new TextBlock
            {
                Text = title,
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            if (!String.IsNullOrEmpty(subtitle))
            {
                var sub = new TextBlock
                {
                    Text = subtitle,
                    FontSize = 11,
                    Opacity = 0.6,
                    Margin = new Thickness(0, 1, 0, 0),
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                sub.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorTertiaryBrush");
                content.Children.Add(sub);
            }

            var item = new ListBoxItem
            {
                Content = content,
                Tag = tag,
                Padding = new Thickness(10, 7, 10, 7),
                HorizontalContentAlignment = HorizontalAlignment.Stretch
            };

            SearchResultsList.Items.Add(item);
        }

        private void OnSearchResultSelected(object sender, SelectionChangedEventArgs e)
        {
            if (SearchResultsList.SelectedItem is ListBoxItem { Tag: string tag })
            {
                // 先清掉选中，避免下次搜同一个结果时 SelectionChanged 不触发
                SearchResultsList.SelectedItem = null;
                SelectSearchResult(tag);
            }
        }

        private void SelectSearchResult(string tag)
        {
            var item = _navItems.FirstOrDefault(x => String.Equals(TagOf(x), tag, StringComparison.OrdinalIgnoreCase));

            if (item?.PageType is null)
                return;

            // 清空搜索框会触发 ApplySearch，把导航恢复出来
            SearchBox.Text = "";
            RootNavigation.Navigate(item.PageType);
        }

        private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F)
            {
                SearchBox.Focus();
                SearchBox.SelectAll();
                e.Handled = true;
            }
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.S)
            {
                // 先把焦点挪走，让还停在输入框里、靠失焦提交的绑定先写回设置
                SaveButton.Focus();

                // 定时器 800ms 才刷新一次，这里马上算一遍，刚改完就按 Ctrl+S 不能失效
                RefreshDirtyState();

                if (SaveButton.IsEnabled && SaveButton.Command?.CanExecute(null) == true)
                    SaveButton.Command.Execute(null);

                e.Handled = true;
            }
        }

        // ── 右上角账号卡 ──────────────────────────────────────────────

        /// <summary>好友开关改了之后重设好友入口，不用重开设置窗口</summary>
        public void RefreshFriendNav()
        {
            bool show = App.Settings.Prop.ShowFriends;
            // 记下开关本身的意图，搜索过滤完之后按这个还原
            _defaultNavVisibility[FriendsNavItem] = show ? Visibility.Visible : Visibility.Collapsed;

            if (String.IsNullOrWhiteSpace(SearchBox.Text))
                FriendsNavItem.Visibility = _defaultNavVisibility[FriendsNavItem];
            else
                ApplySearch(SearchBox.Text);
        }

        private string? _shownBlob;
        private long _avatarUserId;
        private bool _loadingAccount;
        private bool _reloadPending;

        private void AccountCard_Click(object sender, MouseButtonEventArgs e)
            => RootNavigation.Navigate(typeof(AccountsPage));

        /// <summary>换完号让账号卡立刻重读，不用等窗口重新激活</summary>
        public void RefreshAccount()
        {
            _shownBlob = null;
            _avatarUserId = 0;

            // 切号时清掉旧头像
            AccountAvatarBrush.ImageSource = null;

            LoadCurrentAccount();
        }

        private static string? SafeReadBlob()
        {
            try
            {
                return RobloxCookies.ReadBlob();
            }
            catch
            {
                return null;
            }
        }

        private async void LoadCurrentAccount()
        {
            const string LOG_IDENT = "MainWindow::LoadCurrentAccount";

            // 正在读的时候又要重读，记一笔，等这一轮完事再补一次。
            // 直接 return 会把「换完号刷新」这个请求吞掉，卡片就停在旧号上
            if (_loadingAccount)
            {
                _reloadPending = true;
                return;
            }

            _loadingAccount = true;

            try
            {
                string? blob = SafeReadBlob();
                _shownBlob = blob;

                // 先拿本地那份顶着。按当前 cookie 对号优先，换号之后 appStorage.json
                // 还是旧的，只有 Accounts.json 能立刻反映过来
                AccountSnapshot? account = CurrentAccount.ReadSaved(blob) ?? CurrentAccount.ReadLocal();

                if (account is not null)
                    ShowAccount(account);

                var (resolved, fromNetwork) = await CurrentAccount.ResolveAsync(blob);

                if (resolved is not null && (fromNetwork || account is null))
                {
                    account = resolved;
                    ShowAccount(account);
                }
                else if (account is null)
                {
                    // 登录态文件都没有，那就是真的没登录
                    SetAccountText(Strings.Dlg_001, Strings.Dlg_002);
                    AccountAvatarBrush.ImageSource = null;
                }

                if (account is null)
                    return;

                await LoadAvatarAsync(account.UserId, account.Title);
            }
            catch (Exception ex)
            {
                // 走到这儿说明连本地文件都读挂了。卡片保持原样，不要弹窗
                App.Logger.WriteLine(LOG_IDENT, "Failed to load current account");
                App.Logger.WriteException(LOG_IDENT, ex);

                SetAccountText(Strings.Dlg_003, Strings.Dlg_002);
            }
            finally
            {
                _loadingAccount = false;

                if (_reloadPending)
                {
                    _reloadPending = false;
                    LoadCurrentAccount();
                }
            }
        }

        private void ShowAccount(AccountSnapshot account)
        {
            SetAccountText(account.Title, "@" + account.Name);
            AccountCard.ToolTip = String.Format(Strings.Account_Tooltip, account.Title, account.Name);

            // 头像还没下来的这段时间显示首字母，不要留一块空白。
            // 已经有头像就别盖上去，圆形 PNG 的四个角是透明的，会露出来
            if (AccountAvatarBrush.ImageSource is null)
            {
                AccountInitial.Text = String.IsNullOrWhiteSpace(account.Title)
                    ? "?"
                    : account.Title.Substring(0, 1).ToUpperInvariant();
                AccountInitial.Visibility = Visibility.Visible;
            }
        }

        private void SetAccountText(string title, string subtitle)
        {
            AccountDisplayName.Text = title;
            AccountUserName.Text = subtitle;
        }

        /// <summary>
        /// 头像单独一条路，失败不影响名字。取不到就画个首字母，
        /// 至少不会是一块空白
        /// </summary>
        private async Task LoadAvatarAsync(long userId, string displayName)
        {
            if (userId == 0 || userId == _avatarUserId)
                return;

            try
            {
                string url = $"https://thumbnails.roblox.com/v1/users/avatar-headshot?userIds={userId}&size=150x150&format=Png&isCircular=true";

                // 新号第一次取头像时接口会先返回 Pending，过一会儿才有图。给它一次重试
                string? imageUrl = null;

                for (int attempt = 0; attempt < 2 && String.IsNullOrEmpty(imageUrl); attempt++)
                {
                    if (attempt > 0)
                        await Task.Delay(700);

                    var response = await Http.GetJson<ApiArrayResponse<ThumbnailResponse>>(url);
                    imageUrl = response?.Data?.FirstOrDefault()?.ImageUrl;
                }

                if (String.IsNullOrEmpty(imageUrl))
                {
                    App.Logger.WriteLine("MainWindow::LoadAvatar", $"接口没给图，userId={userId}");
                    return;
                }

                BitmapImage? image = await LoadAvatarAsync(imageUrl!);

                if (image is null)
                    return;

                AccountAvatarBrush.ImageSource = image;
                AccountInitial.Visibility = Visibility.Collapsed;
                _avatarUserId = userId;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine("MainWindow::LoadAvatar", $"头像下载失败，改用首字母：{ex.Message}");

                // 没头像就画个圈里带首字母的，别留白
                AccountAvatarBrush.ImageSource = null;
                AccountInitial.Text = String.IsNullOrWhiteSpace(displayName)
                    ? "?"
                    : displayName.Substring(0, 1).ToUpperInvariant();
                AccountInitial.Visibility = Visibility.Visible;
            }
        }

        /// <summary>
        /// 头像走 HttpClient 自己下，不用 BitmapImage 的 UriSource。
        /// 后者用的是 WebRequest，代理和 TLS 那套设置跟 App.HttpClient 不一致，容易下不来。
        /// 图片在 rbxcdn 上，那条链路要强制 IPv4，所以用 App.ImageHttpClient
        /// </summary>
        private static async Task<BitmapImage?> LoadAvatarAsync(string url)
        {
            try
            {
                byte[] bytes = await App.ImageHttpClient.GetByteArrayAsync(url);

                using var stream = new MemoryStream(bytes);

                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = stream;
                image.EndInit();
                image.Freeze();

                return image;
            }
            catch (Exception ex)
            {
                // 头像下不下来不是大事，外面会退回首字母
                App.Logger.WriteLine("MainWindow::LoadAvatar", ex.Message);
                return null;
            }
        }

        public void LoadState()
        {
            if (_state.Width > 0)
                this.Width = _state.Width;

            if (_state.Height > 0)
                this.Height = _state.Height;

            // 副屏在主屏左边或上边时坐标是负的，所以不能再要求 Left/Top > 0，
            // 改成检查上次的位置是不是还落在当前虚拟桌面范围内
            double left = SystemParameters.VirtualScreenLeft;
            double top = SystemParameters.VirtualScreenTop;
            double right = left + SystemParameters.VirtualScreenWidth;
            double bottom = top + SystemParameters.VirtualScreenHeight;

            bool hasSavedPosition = _state.Left != 0 || _state.Top != 0;
            bool onScreen = _state.Left >= left && _state.Top >= top
                && _state.Left < right - 100 && _state.Top < bottom - 100;

            if (hasSavedPosition && onScreen)
            {
                this.WindowStartupLocation = WindowStartupLocation.Manual;
                this.Left = _state.Left;
                this.Top = _state.Top;
            }
        }

        private async void ShowAlreadyRunningSnackbar()
        {
            await Task.Delay(500); // wait for everything to finish loading
            AlreadyRunningSnackbar.Show();
        }

        #region INavigationWindow methods

        public Frame GetFrame() => RootFrame;

        public INavigation GetNavigation() => RootNavigation;

        public bool Navigate(Type pageType) => RootNavigation.Navigate(pageType);

        public void SetPageService(IPageService pageService) => RootNavigation.PageService = pageService;

        public void ShowWindow() => Show();

        public void CloseWindow() => Close();

        #endregion INavigationWindow methods

        private void WpfUiWindow_Closing(object sender, CancelEventArgs e)
        {
            // 点标题栏 X 关窗时焦点不会离开输入框，TextBox 默认的「失焦才提交」不会触发，
            // 刚输入的内容会被当成没改过直接丢掉。关之前把所有输入框的绑定强制写回设置
            CommitPendingTextBindings(this);

            // 关之前再比一次，别等定时器那 800ms 的间隔
            RefreshDirtyState();

            if (_isDirty)
            {
                var result = Frontend.ShowMessageBox(Strings.Menu_UnsavedChanges, MessageBoxImage.Warning, MessageBoxButton.YesNo);

                if (result != MessageBoxResult.Yes)
                {
                    // 取消关闭时窗口状态也不该动，等真正关的时候再存
                    e.Cancel = true;
                    return;
                }
            }

            _dirtyTimer.Stop();

            _state.Width = this.Width;
            _state.Height = this.Height;

            _state.Top = this.Top;
            _state.Left = this.Left;

            App.State.Save();
        }

        private static void CommitPendingTextBindings(DependencyObject root)
        {
            int count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);

            for (int i = 0; i < count; i++)
            {
                DependencyObject child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);

                if (child is TextBox box)
                    box.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();

                CommitPendingTextBindings(child);
            }
        }

        private void WpfUiWindow_Closed(object sender, EventArgs e)
        {
            if (App.LaunchSettings.TestModeFlag.Active)
                LaunchHandler.LaunchRoblox(LaunchMode.Player);
            else
                App.SoftTerminate();
        }
    }
}
