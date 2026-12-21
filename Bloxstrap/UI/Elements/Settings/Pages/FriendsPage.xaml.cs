using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

using Bloxstrap.Integrations;

// 同 FastFlagProfilesPage：不能 using Wpf.Ui.Controls，那边有个 MessageBox 会撞名
using InfoBarSeverity = Wpf.Ui.Controls.InfoBarSeverity;
using SymbolRegular = Wpf.Ui.Common.SymbolRegular;

namespace Bloxstrap.UI.Elements.Settings.Pages
{
    /// <summary>一张好友卡。Avatar 后填，填上之前显示首字母。</summary>
    public class FriendItem : INotifyPropertyChanged
    {
        private ImageSource? _avatar;

        public long UserId { get; set; }
        public int Rank { get; set; }
        public string Title { get; set; } = "";
        public string Status { get; set; } = "";
        public string Initial { get; set; } = "?";
        public Brush StatusBrush { get; set; } = Brushes.Gray;
        public Visibility JoinVisibility { get; set; } = Visibility.Collapsed;
        public string? JoinLink { get; set; }

        public ImageSource? Avatar
        {
            get => _avatar;
            set
            {
                _avatar = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Avatar)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    /// <summary>一段卡片，带一个标题。按状态排序时一段一个状态。</summary>
    public class FriendSection
    {
        public string Title { get; set; } = "";
        public List<FriendItem> Members { get; set; } = new();
    }

    /// <summary>
    /// 好友列表。数据来自 friends / presence / thumbnails 三个接口，
    /// 加入按钮走 roblox:// 深链，和「最近玩过」的重进是同一条路。
    ///
    /// 状态分三段：游戏中 > 在线（含 Studio）> 离线。presence 走不通时退到
    /// friends/online，只能分出在线和离线。
    /// </summary>
    public partial class FriendsPage
    {
        private const string LOG_IDENT = "FriendsPage";

        // 排不进前三段的状态，只有 presence 整个拿不到时才会出现
        private const int UnknownRank = 3;

        private enum SortMode
        {
            Status,
            NameAsc,
            NameDesc
        }

        private static readonly Brush InGameBrush = Frozen(Color.FromRgb(0x4C, 0xC5, 0x6A));
        private static readonly Brush OnlineBrush = Frozen(Color.FromRgb(0x3B, 0x9B, 0xFF));
        private static readonly Brush OfflineBrush = Frozen(Color.FromRgb(0x8A, 0x8A, 0x8A));

        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(60) };

        // 排序切换不重新拉接口，原始数据留着
        private List<FriendEntry> _friends = new();
        private Dictionary<long, FriendPresence> _presences = new();
        private bool _presenceLoaded = true;

        // 排序换一次会重建卡片，头像从这儿拿，不会重新下载
        private readonly Dictionary<long, ImageSource> _avatars = new();

        // 当前铺在界面上的那批卡片，头像下完直接往上补
        private List<FriendItem> _rendered = new();

        private SortMode _sort = SortMode.Status;
        private CancellationTokenSource? _cts;
        private bool _loading;

        // 上一轮还没结束时又有人要刷新（手动点刷新、定时器到点），记下来等这轮完了补一次
        private bool _reloadPending;
        private bool _pendingSilent = true;

        // 连续失败次数，用来把轮询间隔从 60s 拉到 120s / 300s，成功或手动重试清零
        private int _failStreak;

        // 计数数字滚动：记着上一次显示的值，新值来了从旧值缓动过去
        private DispatcherTimer? _countAnim;
        private int _shownCount = -1;
        private int _shownInGame = -1;

        public FriendsPage()
        {
            InitializeComponent();

            _timer.Tick += async (_, _) => await ReloadAsync(true);

            Loaded += async (_, _) =>
            {
                _timer.Start();
                await ReloadAsync(false);
            };

            Unloaded += (_, _) =>
            {
                _timer.Stop();
                _cts?.Cancel();
                _countAnim?.Stop();
                _countAnim = null;
            };
        }

        private async Task ReloadAsync(bool silent)
        {
            if (_loading)
            {
                // 不直接 return，不然用户在加载途中点「刷新」会被吞掉
                _reloadPending = true;
                _pendingSilent &= silent;
                return;
            }

            _loading = true;
            _reloadPending = false;
            _pendingSilent = true;

            _cts?.Cancel();
            _cts?.Dispose();
            _cts = new CancellationTokenSource();

            CancellationToken token = _cts.Token;

            try
            {
                string? blob = RobloxCookies.ReadBlob();
                string? cookie = blob is null ? null : RobloxCookies.ReadAuthCookie(blob);

                if (String.IsNullOrEmpty(cookie))
                {
                    _friends = new();
                    SectionList.ItemsSource = null;
                    ClearCount();
                    SetState(Strings.Friends_NotLoggedIn, SymbolRegular.People24, false);
                    return;
                }

                if (!silent)
                {
                    Info(Strings.Friends_Title, Strings.Friends_Loading, InfoBarSeverity.Informational);

                    // 第一次打开还没有任何卡片时给个转圈，别让页面空着
                    if (_friends.Count == 0)
                        SetLoading();
                }

                AccountSnapshot? account = CurrentAccount.ReadSaved(blob) ?? CurrentAccount.ReadLocal();

                if (account is null || account.UserId == 0)
                {
                    var (resolved, _) = await CurrentAccount.ResolveAsync(blob);
                    account = resolved;
                }

                if (account is null || account.UserId == 0)
                {
                    _friends = new();
                    SectionList.ItemsSource = null;
                    ClearCount();
                    SetState(Strings.Friends_LoadFailed, SymbolRegular.Warning24, true);
                    return;
                }

                List<FriendEntry> friends = await FriendsService.GetFriendsAsync(cookie, account.UserId, token);

                List<long> ids = friends.Select(x => x.Id).ToList();

                // 状态单独兜两层：presence 拿不到就退到 friends/online，
                // 两边都挂了才显示未知，但好友照样列出来
                bool presenceFallback = false;

                _presenceLoaded = true;

                if (ids.Count == 0)
                {
                    _presences = new Dictionary<long, FriendPresence>();
                }
                else
                {
                    try
                    {
                        _presences = await FriendsService.GetPresenceAsync(cookie, ids, token);
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        App.Logger.WriteLine(LOG_IDENT, "Presence failed, falling back to friends/online");
                        App.Logger.WriteException(LOG_IDENT, ex);

                        try
                        {
                            _presences = await FriendsService.GetOnlineFriendsAsync(cookie, account.UserId, token);
                            presenceFallback = true;
                        }
                        catch (OperationCanceledException) when (token.IsCancellationRequested)
                        {
                            throw;
                        }
                        catch (Exception fallbackEx)
                        {
                            App.Logger.WriteLine(LOG_IDENT, "friends/online also failed");
                            App.Logger.WriteException(LOG_IDENT, fallbackEx);

                            _presences = new Dictionary<long, FriendPresence>();
                            _presenceLoaded = false;
                        }
                    }
                }

                _friends = friends;

                Dictionary<long, string> headshots = ids.Count == 0
                    ? new Dictionary<long, string>()
                    : await FriendsService.GetHeadshotsAsync(ids, token);

                Render();

                await LoadAvatarsAsync(headshots, token);

                // 头像下完之后只补图，不重建卡片
                foreach (FriendItem item in _rendered)
                {
                    if (item.Avatar is null && _avatars.TryGetValue(item.UserId, out ImageSource? image))
                        item.Avatar = image;
                }

                if (presenceFallback)
                {
                    if (!silent)
                        Info(Strings.Friends_Title, Strings.Friends_PresenceFailed, InfoBarSeverity.Warning);
                }
                else
                {
                    StatusBar.IsOpen = false;
                }

                SetPollInterval(true);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // 页面已经切走，这一轮结果丢掉
            }
            catch (Exception ex)
            {
                bool firstFailure = _failStreak == 0;
                SetPollInterval(false);

                // 静默轮询连续失败只在第一次记日志，避免刷屏
                if (!silent || firstFailure)
                {
                    App.Logger.WriteLine(LOG_IDENT, "Failed to load friends");
                    App.Logger.WriteException(LOG_IDENT, ex);
                }

                // 已经列出好友就别把列表清掉，原因挂在上面那条提示里
                if (_friends.Count == 0)
                {
                    ClearCount();
                    SetState(String.Format(Strings.Friends_LoadFailed_Detail, Describe(ex)), SymbolRegular.Warning24, true);
                }

                if (!silent)
                    Info(Strings.Friends_Title, String.Format(Strings.Friends_LoadFailed_Detail, Describe(ex)), InfoBarSeverity.Error);
            }
            finally
            {
                _loading = false;

                // 这一轮期间有人要刷新，补一次。页面已经切走（token 已取消）就不补了
                if (_reloadPending && !token.IsCancellationRequested)
                {
                    bool silentNext = _pendingSilent;
                    _reloadPending = false;
                    _pendingSilent = true;
                    await ReloadAsync(silentNext);
                }
            }
        }

        /// <summary>把当前数据和排序方式铺到界面上。排序只重跑这一步，不碰网络。</summary>
        private void Render()
        {
            if (_friends.Count == 0)
            {
                SectionList.ItemsSource = null;
                _rendered = new();
                ClearCount();
                SetState(Strings.Friends_Empty, SymbolRegular.People24, false);
                return;
            }

            var items = _friends.Select(MakeItem).ToList();
            _rendered = items;

            List<FriendSection> sections;

            if (_sort == SortMode.Status)
            {
                sections = items
                    .GroupBy(x => x.Rank)
                    .OrderBy(g => g.Key)
                    .Select(g => new FriendSection
                    {
                        Title = $"{SectionTitle(g.Key)} · {g.Count()}",
                        Members = g.OrderBy(x => x.Title, StringComparer.CurrentCultureIgnoreCase).ToList()
                    })
                    .ToList();
            }
            else
            {
                IEnumerable<FriendItem> ordered = _sort == SortMode.NameAsc
                    ? items.OrderBy(x => x.Title, StringComparer.CurrentCultureIgnoreCase)
                    : items.OrderByDescending(x => x.Title, StringComparer.CurrentCultureIgnoreCase);

                sections = new List<FriendSection>
                {
                    new()
                    {
                        Title = $"{Strings.Friends_Title} · {items.Count}",
                        Members = ordered.ToList()
                    }
                };
            }

            SectionList.ItemsSource = sections;
            StatePanel.Visibility = Visibility.Collapsed;

            int inGame = items.Count(x => x.Rank == 0);

            AnimateCount(items.Count, inGame);
        }

        /// <summary>清空计数，同时停掉还没滚完的动画。</summary>
        private void ClearCount()
        {
            _countAnim?.Stop();
            _countAnim = null;
            _shownCount = -1;
            _shownInGame = -1;
            CountText.Text = "";
        }

        /// <summary>
        /// 好友数变化时数字从旧值缓动到新值（360ms，ease-out）。首次显示或数值没变直接写文本，
        /// 不折腾。轮询每 60 秒一次，数字变了才动一下，不会一直闪。
        /// </summary>
        private void AnimateCount(int count, int inGame)
        {
            _countAnim?.Stop();
            _countAnim = null;

            int fromCount = _shownCount < 0 ? count : _shownCount;
            int fromInGame = _shownInGame < 0 ? inGame : _shownInGame;

            _shownCount = count;
            _shownInGame = inGame;

            if (fromCount == count && fromInGame == inGame)
            {
                CountText.Text = String.Format(Strings.Friends_Count, count, inGame);
                return;
            }

            DateTime started = DateTime.UtcNow;
            TimeSpan duration = TimeSpan.FromMilliseconds(360);

            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };

            timer.Tick += (_, _) =>
            {
                double t = Math.Clamp((DateTime.UtcNow - started).TotalMilliseconds / duration.TotalMilliseconds, 0, 1);
                double eased = 1 - Math.Pow(1 - t, 3);

                int c = (int)Math.Round(fromCount + (count - fromCount) * eased);
                int g = (int)Math.Round(fromInGame + (inGame - fromInGame) * eased);

                CountText.Text = String.Format(Strings.Friends_Count, c, g);

                if (t >= 1)
                {
                    timer.Stop();
                    CountText.Text = String.Format(Strings.Friends_Count, count, inGame);
                }
            };

            _countAnim = timer;
            timer.Start();
        }

        private FriendItem MakeItem(FriendEntry friend)
        {
            FriendPresence? presence = _presences.GetValueOrDefault(friend.Id);
            bool inGame = presence is { PresenceType: 2 } && presence.PlaceId > 0;

            return new FriendItem
            {
                UserId = friend.Id,
                Rank = _presenceLoaded ? Rank(presence) : UnknownRank,
                Title = friend.Title,
                Initial = InitialOf(friend.Title),
                Status = BuildStatus(presence, _presenceLoaded),
                StatusBrush = StatusBrushFor(presence),
                JoinVisibility = inGame ? Visibility.Visible : Visibility.Collapsed,
                JoinLink = inGame ? FriendsService.BuildJoinLink(presence!) : null,
                Avatar = _avatars.GetValueOrDefault(friend.Id)
            };
        }

        /// <summary>给用户看的原因，能拿到状态码就带状态码。</summary>
        private static string Describe(Exception ex) => ex switch
        {
            HttpRequestException { StatusCode: HttpStatusCode code } => $"HTTP {(int)code}",
            InvalidHTTPResponseException => ex.Message,
            TaskCanceledException => "timeout",
            _ => ex.Message
        };

        private async Task LoadAvatarsAsync(Dictionary<long, string> headshots, CancellationToken token)
        {
            var missing = headshots
                .Where(x => !_avatars.ContainsKey(x.Key))
                .ToList();

            if (missing.Count == 0)
                return;

            using var gate = new SemaphoreSlim(6);

            var tasks = missing.Select(async pair =>
            {
                await gate.WaitAsync(token);

                try
                {
                    byte[] bytes = await App.ImageHttpClient.GetByteArrayAsync(pair.Value, token);

                    using var stream = new MemoryStream(bytes);

                    var image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.StreamSource = stream;
                    image.EndInit();
                    image.Freeze();

                    return (Id: pair.Key, Image: (ImageSource?)image);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"头像下载失败 {pair.Key}：{ex.Message}");
                    return (Id: pair.Key, Image: (ImageSource?)null);
                }
                finally
                {
                    gate.Release();
                }
            });

            var results = await Task.WhenAll(tasks);

            foreach (var (id, image) in results)
            {
                if (image is not null)
                    _avatars[id] = image;
            }
        }

        private static int Rank(FriendPresence? presence) => presence?.PresenceType switch
        {
            2 => 0,
            1 or 3 => 1,
            _ => 2
        };

        private static string SectionTitle(int rank) => rank switch
        {
            0 => Strings.Friends_Group_InGame,
            1 => Strings.Friends_Group_Online,
            2 => Strings.Friends_Group_Offline,
            _ => Strings.Friends_Group_Unknown
        };

        private static string BuildStatus(FriendPresence? presence, bool presenceLoaded)
        {
            if (!presenceLoaded)
                return Strings.Friends_Status_Unknown;

            if (presence is null)
                return Strings.Friends_Status_Offline;

            return presence.PresenceType switch
            {
                2 => String.IsNullOrWhiteSpace(presence.LastLocation)
                    ? Strings.Friends_Status_Online
                    : String.Format(Strings.Friends_Status_InGame, presence.LastLocation),
                3 => Strings.Friends_Status_Studio,
                1 => Strings.Friends_Status_Online,
                _ => Strings.Friends_Status_Offline
            };
        }

        private static Brush StatusBrushFor(FriendPresence? presence) => presence?.PresenceType switch
        {
            2 => InGameBrush,
            1 or 3 => OnlineBrush,
            _ => OfflineBrush
        };

        private static string InitialOf(string title)
            => String.IsNullOrWhiteSpace(title) ? "?" : title[..1].ToUpperInvariant();

        private static Brush Frozen(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        /// <summary>成功或手动重试回到 60s；连续失败 120s 起、300s 封顶。</summary>
        private void SetPollInterval(bool ok)
        {
            if (ok)
            {
                _failStreak = 0;
                _timer.Interval = TimeSpan.FromSeconds(60);
                return;
            }

            _failStreak++;

            _timer.Interval = _failStreak == 1
                ? TimeSpan.FromSeconds(120)
                : TimeSpan.FromSeconds(300);
        }

        private async void OnRefresh(object sender, RoutedEventArgs e)
        {
            SetPollInterval(true);
            await ReloadAsync(false);
        }

        private void OnSortChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            // XAML 解析时 IsSelected="True" 就会触发一次，那会儿控件还没建完
            if (SectionList is null)
                return;

            _sort = SortBox.SelectedIndex switch
            {
                1 => SortMode.NameAsc,
                2 => SortMode.NameDesc,
                _ => SortMode.Status
            };

            Render();
        }

        private void OnJoin(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is not FriendItem item || String.IsNullOrEmpty(item.JoinLink))
                return;

            try
            {
                App.Logger.WriteLine(LOG_IDENT, $"Joining {item.Title} with {item.JoinLink}");

                // 拉一个新的自身进程带 roblox:// 参数，和「快速启动」页同一个做法。
                // 这样走完整的 Luckstrap 启动流程，模组和 flag 都会生效
                Process.Start(new ProcessStartInfo
                {
                    FileName = Paths.Process,
                    Arguments = $"\"{item.JoinLink}\"",
                    UseShellExecute = true
                });

                Info(Strings.Friends_JoinTitle, String.Format(Strings.Friends_Joining, item.Title), InfoBarSeverity.Success);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Join failed");
                App.Logger.WriteException(LOG_IDENT, ex);

                Info(Strings.Friends_JoinTitle, Strings.Friends_JoinFailed, InfoBarSeverity.Error);
            }
        }

        private void SetLoading()
        {
            StateText.Text = Strings.Friends_Loading;
            StateIcon.Visibility = Visibility.Collapsed;
            StateProgress.Visibility = Visibility.Visible;
            StateRetry.Visibility = Visibility.Collapsed;
            StatePanel.Visibility = Visibility.Visible;
        }

        private void SetState(string text, SymbolRegular icon, bool retry)
        {
            StateText.Text = text;
            StateIcon.Symbol = icon;
            StateIcon.Visibility = Visibility.Visible;
            StateProgress.Visibility = Visibility.Collapsed;
            StateRetry.Visibility = retry ? Visibility.Visible : Visibility.Collapsed;
            StatePanel.Visibility = Visibility.Visible;
        }

        private void Info(string title, string message, InfoBarSeverity severity)
        {
            StatusBar.Title = title;
            StatusBar.Message = message;
            StatusBar.Severity = severity;
            StatusBar.IsOpen = true;
        }
    }
}
