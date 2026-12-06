using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

using Bloxstrap.Integrations;

// 同 FastFlagProfilesPage：不能 using Wpf.Ui.Controls，那边有个 MessageBox 会撞名
using InfoBarSeverity = Wpf.Ui.Controls.InfoBarSeverity;

namespace Bloxstrap.UI.Elements.Settings.Pages
{
    /// <summary>列表里的一行。Avatar 后填，填上之前显示首字母。</summary>
    public class FriendItem : INotifyPropertyChanged
    {
        private ImageSource? _avatar;

        public long UserId { get; set; }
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

    /// <summary>
    /// 好友列表。数据来自 friends / presence / thumbnails 三个接口，
    /// 加入按钮走 roblox:// 深链，和「最近玩过」的重进是同一条路。
    /// </summary>
    public partial class FriendsPage
    {
        private const string LOG_IDENT = "FriendsPage";

        private static readonly Brush InGameBrush = Frozen(Color.FromRgb(0x4C, 0xC5, 0x6A));
        private static readonly Brush OnlineBrush = Frozen(Color.FromRgb(0x3B, 0x9B, 0xFF));
        private static readonly Brush StudioBrush = Frozen(Color.FromRgb(0xB0, 0x7C, 0xFF));
        private static readonly Brush OfflineBrush = Frozen(Color.FromRgb(0x8A, 0x8A, 0x8A));

        private readonly ObservableCollection<FriendItem> _items = new();

        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(60) };

        private CancellationTokenSource? _cts;
        private bool _loading;

        public FriendsPage()
        {
            InitializeComponent();

            FriendList.ItemsSource = _items;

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
            };
        }

        private async Task ReloadAsync(bool silent)
        {
            if (_loading)
                return;

            _loading = true;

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
                    _items.Clear();
                    CountText.Text = "";
                    ShowEmpty(Strings.Friends_NotLoggedIn);
                    return;
                }

                if (!silent)
                    Info(Strings.Friends_Title, Strings.Friends_Loading, InfoBarSeverity.Informational);

                AccountSnapshot? account = CurrentAccount.ReadSaved(blob) ?? CurrentAccount.ReadLocal();

                if (account is null || account.UserId == 0)
                {
                    var (resolved, _) = await CurrentAccount.ResolveAsync(blob);
                    account = resolved;
                }

                if (account is null || account.UserId == 0)
                {
                    _items.Clear();
                    CountText.Text = "";
                    ShowEmpty(Strings.Friends_LoadFailed);
                    return;
                }

                List<FriendEntry> friends = await FriendsService.GetFriendsAsync(cookie, account.UserId, token);

                List<long> ids = friends.Select(x => x.Id).ToList();

                // 状态接口单独兜一层：查不到状态也照样把好友列出来
                bool presenceLoaded = true;
                Dictionary<long, FriendPresence> presences;

                try
                {
                    presences = ids.Count == 0
                        ? new Dictionary<long, FriendPresence>()
                        : await FriendsService.GetPresenceAsync(cookie, ids, token);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, "Presence failed");
                    App.Logger.WriteException(LOG_IDENT, ex);

                    presences = new Dictionary<long, FriendPresence>();
                    presenceLoaded = false;
                }

                Dictionary<long, string> headshots = ids.Count == 0
                    ? new Dictionary<long, string>()
                    : await FriendsService.GetHeadshotsAsync(ids, token);

                var ordered = friends
                    .OrderBy(x => Rank(presences.GetValueOrDefault(x.Id)))
                    .ThenBy(x => x.Title, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();

                var items = new List<FriendItem>();

                foreach (FriendEntry friend in ordered)
                {
                    FriendPresence? presence = presences.GetValueOrDefault(friend.Id);
                    bool inGame = presence is { PresenceType: 2, PlaceId: > 0 };

                    items.Add(new FriendItem
                    {
                        UserId = friend.Id,
                        Title = friend.Title,
                        Initial = InitialOf(friend.Title),
                        Status = BuildStatus(presence, presenceLoaded),
                        StatusBrush = StatusBrushFor(presence),
                        JoinVisibility = inGame ? Visibility.Visible : Visibility.Collapsed,
                        JoinLink = inGame ? FriendsService.BuildJoinLink(presence!) : null
                    });
                }

                _items.Clear();

                foreach (FriendItem item in items)
                    _items.Add(item);

                if (items.Count == 0)
                {
                    CountText.Text = "";
                    ShowEmpty(Strings.Friends_Empty);
                }
                else
                {
                    EmptyText.Visibility = Visibility.Collapsed;
                    CountText.Text = String.Format(Strings.Friends_Count, items.Count, items.Count(x => x.JoinVisibility == Visibility.Visible));
                }

                StatusBar.IsOpen = false;

                await LoadAvatarsAsync(items, headshots, token);
            }
            catch (OperationCanceledException)
            {
                // 页面已经切走，这一轮结果丢掉
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Failed to load friends");
                App.Logger.WriteException(LOG_IDENT, ex);

                if (_items.Count == 0)
                    ShowEmpty(Strings.Friends_LoadFailed);

                if (!silent)
                    Info(Strings.Friends_Title, String.Format(Strings.Friends_LoadFailed_Detail, ex.Message), InfoBarSeverity.Error);
            }
            finally
            {
                _loading = false;
            }
        }

        private static async Task LoadAvatarsAsync(List<FriendItem> items, Dictionary<long, string> headshots, CancellationToken token)
        {
            if (items.Count == 0 || headshots.Count == 0)
                return;

            using var gate = new SemaphoreSlim(6);

            var tasks = items
                .Where(x => headshots.ContainsKey(x.UserId))
                .Select(async item =>
                {
                    await gate.WaitAsync(token);

                    try
                    {
                        byte[] bytes = await App.ImageHttpClient.GetByteArrayAsync(headshots[item.UserId], token);

                        using var stream = new MemoryStream(bytes);

                        var image = new BitmapImage();
                        image.BeginInit();
                        image.CacheOption = BitmapCacheOption.OnLoad;
                        image.StreamSource = stream;
                        image.EndInit();
                        image.Freeze();

                        return (item, image);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        App.Logger.WriteLine(LOG_IDENT, $"头像下载失败 {item.UserId}：{ex.Message}");
                        return (item, (BitmapImage?)null);
                    }
                    finally
                    {
                        gate.Release();
                    }
                });

            var results = await Task.WhenAll(tasks);

            foreach (var (item, image) in results)
            {
                if (image is not null)
                    item.Avatar = image;
            }
        }

        private static int Rank(FriendPresence? presence) => presence?.PresenceType switch
        {
            2 => 0,
            3 => 1,
            1 => 2,
            _ => 3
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
            3 => StudioBrush,
            1 => OnlineBrush,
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

        private async void OnRefresh(object sender, RoutedEventArgs e) => await ReloadAsync(false);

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

        private void ShowEmpty(string text)
        {
            EmptyText.Text = text;
            EmptyText.Visibility = Visibility.Visible;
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
