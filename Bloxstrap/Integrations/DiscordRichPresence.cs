using System.Windows;
using Bloxstrap.Models.RobloxApi;
using DiscordRPC;

namespace Bloxstrap.Integrations
{
    public class DiscordRichPresence : IDisposable
    {
        // Discord 状态栏里显示的应用名和图标，是由 Discord 后台注册的那个 Application 决定的，
        // 代码里改不了。下面这串是 discord.com/developers/applications 里我们自己建的 Luckstrap 应用，
        // 名字和图标都在那个后台改，改完要等 Discord 客户端缓存刷新才看得到。
        public const string DiscordApplicationId = "1573974229865595020";

        // 设置里改完 Discord 相关开关，用它立刻重推一次状态
        public static DiscordRichPresence? Current { get; private set; }

        // 启动器图标。Discord 客户端会把 https 直链转成 mp:external，不用在应用后台上传资源。
        // raw.githubusercontent.com 在国内经常连不上，用 jsdelivr 的镜像
        private const string LauncherIconUrl = "https://cdn.jsdelivr.net/gh/hckerelauk-git/Luckstrap@main/Images/Luckstrap.png";

        private readonly DiscordRpcClient _rpcClient = new(DiscordApplicationId);

        // 关了游戏跟踪就没有 ActivityWatcher，这时只推主页状态
        private readonly ActivityWatcher? _activityWatcher;
        private readonly Queue<Message> _messageQueue = new();

        // 网页版 Discord 的桥，只有设置里开了才存在
        private ArRpcBridge? _arRpc;

        private DiscordRPC.RichPresence? _currentPresence;
        private DiscordRPC.RichPresence? _originalPresence;

        private FixedSizeList<ThumbnailCacheEntry> _thumbnailCache = new FixedSizeList<ThumbnailCacheEntry>(20);

        // 作者图标缓存
        private readonly Dictionary<long, string?> _creatorIconCache = new();

        private ulong? _smallImgBeingFetched = null;
        private ulong? _largeImgBeingFetched = null;
        private CancellationTokenSource? _fetchThumbnailsToken;

        private bool _visible = true;

        // 客户端连不连 Discord 由「显示游戏活动」决定，关着就不建连接
        private bool _clientStarted;

        // 每次重新算状态递增。await 回来发现变了就放弃，避免旧的请求覆盖新状态
        private int _presenceGeneration;

        public DiscordRichPresence(ActivityWatcher? activityWatcher)
        {
            const string LOG_IDENT = "DiscordRichPresence";

            _activityWatcher = activityWatcher;
            Current = this;

            if (_activityWatcher is not null)
            {
                _activityWatcher.OnGameJoin += (_, _) => Task.Run(() => SetCurrentGame());
                _activityWatcher.OnGameLeave += (_, _) => Task.Run(() => SetCurrentGame());
                _activityWatcher.OnRPCMessage += (_, message) => ProcessRPCMessage(message);
            }

            _rpcClient.OnReady += (_, e) =>
                App.Logger.WriteLine(LOG_IDENT, $"Received ready from user {e.User} ({e.User.ID})");

            _rpcClient.OnPresenceUpdate += (_, e) =>
                App.Logger.WriteLine(LOG_IDENT, "Presence updated");

            _rpcClient.OnError += (_, e) =>
                App.Logger.WriteLine(LOG_IDENT, $"An RPC error occurred - {e.Message}");

            _rpcClient.OnConnectionEstablished += (_, e) =>
                App.Logger.WriteLine(LOG_IDENT, "Established connection with Discord RPC");

            //spams log as it tries to connect every ~15 sec when discord is closed so not now
            //_rpcClient.OnConnectionFailed += (_, e) =>
            //    App.Logger.WriteLine(LOG_IDENT, "Failed to establish connection with Discord RPC");

            _rpcClient.OnClose += (_, e) =>
                App.Logger.WriteLine(LOG_IDENT, $"Lost connection to Discord RPC - {e.Reason} ({e.Code})");

            if (App.Settings.Prop.UseDiscordRichPresence)
            {
                StartClient();

                // 启动时游戏还没进服务器，先把主页状态推上去
                _ = Task.Run(() => SetCurrentGame());
            }
        }

        private void StartClient()
        {
            if (_clientStarted)
                return;

            _clientStarted = true;
            _rpcClient.Initialize();
        }

        public void ProcessRPCMessage(Message message, bool implicitUpdate = true)
        {
            const string LOG_IDENT = "DiscordRichPresence::ProcessRPCMessage";

            if (message.Command != "SetRichPresence" && message.Command != "SetLaunchData")
                return;

            // 没进游戏时收到的是上一个进程残留的消息，套到主页状态上会把详情改成游戏名
            if (_activityWatcher?.InGame != true)
                return;

            if (_currentPresence is null || _originalPresence is null)
            {
                App.Logger.WriteLine(LOG_IDENT, "Presence is not set, enqueuing message");

                if (_messageQueue.Count >= 50)
                {
                    App.Logger.WriteLine(LOG_IDENT, "Message queue is full, dropping the oldest one");
                    _messageQueue.Dequeue();
                }

                _messageQueue.Enqueue(message);
                return;
            }

            // a lot of repeated code here, could this somehow be cleaned up?

            if (message.Command == "SetLaunchData")
            {
                _currentPresence.Buttons = GetButtons();
            }
            else if (message.Command == "SetRichPresence")
            {
                ProcessSetRichPresence(message, implicitUpdate);
            }

            if (implicitUpdate)
                UpdatePresence();
        }

        private void AddToThumbnailCache(ulong id, string? url)
        {
            if (url != null)
                _thumbnailCache.Add(new ThumbnailCacheEntry { Id = id, Url = url });
        }

        private async Task UpdatePresenceIconsAsync(ulong? smallImg, ulong? largeImg, bool implicitUpdate, CancellationToken token)
        {
            Debug.Assert(smallImg != null || largeImg != null);

            try
            {
                if (smallImg != null && largeImg != null)
                {
                    string?[] urls = await Thumbnails.GetThumbnailUrlsAsync(new List<ThumbnailRequest>
                    {
                        new ThumbnailRequest
                        {
                            TargetId = (ulong)smallImg,
                            Type = "Asset",
                            Size = "512x512",
                            IsCircular = false
                        },
                        new ThumbnailRequest
                        {
                            TargetId = (ulong)largeImg,
                            Type = "Asset",
                            Size = "512x512",
                            IsCircular = false
                        }
                    }, token);

                    string? smallUrl = urls[0];
                    string? largeUrl = urls[1];

                    AddToThumbnailCache((ulong)smallImg, smallUrl);
                    AddToThumbnailCache((ulong)largeImg, largeUrl);

                    if (_currentPresence != null)
                    {
                        if (!String.IsNullOrEmpty(smallUrl))
                            _currentPresence.Assets.SmallImageKey = smallUrl;

                        if (!String.IsNullOrEmpty(largeUrl))
                            _currentPresence.Assets.LargeImageKey = largeUrl;
                    }
                }
                else if (smallImg != null)
                {
                    string? url = await Thumbnails.GetThumbnailUrlAsync(new ThumbnailRequest
                    {
                        TargetId = (ulong)smallImg,
                        Type = "Asset",
                        Size = "512x512",
                        IsCircular = false
                    }, token);

                    AddToThumbnailCache((ulong)smallImg, url);

                    if (_currentPresence != null && !String.IsNullOrEmpty(url))
                        _currentPresence.Assets.SmallImageKey = url;
                }
                else if (largeImg != null)
                {
                    string? url = await Thumbnails.GetThumbnailUrlAsync(new ThumbnailRequest
                    {
                        TargetId = (ulong)largeImg,
                        Type = "Asset",
                        Size = "512x512",
                        IsCircular = false
                    }, token);

                    AddToThumbnailCache((ulong)largeImg, url);

                    if (_currentPresence != null && !String.IsNullOrEmpty(url))
                        _currentPresence.Assets.LargeImageKey = url;
                }

                if (implicitUpdate)
                    UpdatePresence();
            }
            catch (OperationCanceledException)
            {
                // 下一轮缩略图请求把它取消了，状态由新一轮负责
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("DiscordRichPresence::UpdatePresenceIcons", ex);
            }
            finally
            {
                // 只清自己这一轮的标记。取消后立刻发的新请求不能被这里清掉
                if (smallImg != null && _smallImgBeingFetched == smallImg)
                    _smallImgBeingFetched = null;

                if (largeImg != null && _largeImgBeingFetched == largeImg)
                    _largeImgBeingFetched = null;
            }
        }

        private void ProcessSetRichPresence(Message message, bool implicitUpdate)
        {
            const string LOG_IDENT = "DiscordRichPresence::ProcessSetRichPresence";
            Models.BloxstrapRPC.RichPresence? presenceData;

            Debug.Assert(_currentPresence is not null);
            Debug.Assert(_originalPresence is not null);

            if (_fetchThumbnailsToken != null)
            {
                _fetchThumbnailsToken.Cancel();
                _fetchThumbnailsToken = null;
            }

            try
            {
                presenceData = message.Data.Deserialize<Models.BloxstrapRPC.RichPresence>();
            }
            catch (Exception)
            {
                App.Logger.WriteLine(LOG_IDENT, "Failed to parse message! (JSON deserialization threw an exception)");
                return;
            }

            if (presenceData is null)
            {
                App.Logger.WriteLine(LOG_IDENT, "Failed to parse message! (JSON deserialization returned null)");
                return;
            }

            if (presenceData.Details is not null)
            {
                if (presenceData.Details.Length > 128)
                    App.Logger.WriteLine(LOG_IDENT, $"Details cannot be longer than 128 characters");
                else if (presenceData.Details == "<reset>")
                    _currentPresence.Details = _originalPresence.Details;
                else
                    _currentPresence.Details = presenceData.Details;
            }

            if (presenceData.State is not null)
            {
                if (presenceData.State.Length > 128)
                    App.Logger.WriteLine(LOG_IDENT, $"State cannot be longer than 128 characters");
                else if (presenceData.State == "<reset>")
                    _currentPresence.State = _originalPresence.State;
                else
                    _currentPresence.State = presenceData.State;
            }

            if (presenceData.TimestampStart == 0)
                _currentPresence.Timestamps.Start = null;
            else if (presenceData.TimestampStart is not null)
                _currentPresence.Timestamps.StartUnixMilliseconds = presenceData.TimestampStart * 1000;

            if (presenceData.TimestampEnd == 0)
                _currentPresence.Timestamps.End = null;
            else if (presenceData.TimestampEnd is not null)
                _currentPresence.Timestamps.EndUnixMilliseconds = presenceData.TimestampEnd * 1000;

            // set these to start fetching
            ulong? smallImgFetch = null;
            ulong? largeImgFetch = null;

            // 开了「显示 Roblox 账户」就不让游戏改小图
            if (presenceData.SmallImage is not null && !App.Settings.Prop.ShowAccountOnRichPresence)
            {
                if (presenceData.SmallImage.Clear)
                {
                    _currentPresence.Assets.SmallImageKey = "";
                    _smallImgBeingFetched = null;
                }
                else if (presenceData.SmallImage.Reset)
                {
                    _currentPresence.Assets.SmallImageText = _originalPresence.Assets.SmallImageText;
                    _currentPresence.Assets.SmallImageKey = _originalPresence.Assets.SmallImageKey;
                    _smallImgBeingFetched = null;
                }
                else
                {
                    if (presenceData.SmallImage.AssetId is not null)
                    {
                        ThumbnailCacheEntry? entry = _thumbnailCache.FirstOrDefault(x => x.Id == presenceData.SmallImage.AssetId);

                        if (entry == null)
                        {
                            smallImgFetch = presenceData.SmallImage.AssetId;
                        }
                        else
                        {
                            _currentPresence.Assets.SmallImageKey = entry.Url;
                            _smallImgBeingFetched = null;
                        }
                    }

                    if (presenceData.SmallImage.HoverText is not null)
                        _currentPresence.Assets.SmallImageText = presenceData.SmallImage.HoverText;
                }
            }

            if (presenceData.LargeImage is not null)
            {
                if (presenceData.LargeImage.Clear)
                {
                    _currentPresence.Assets.LargeImageKey = "";
                    _largeImgBeingFetched = null;
                }
                else if (presenceData.LargeImage.Reset)
                {
                    _currentPresence.Assets.LargeImageText = _originalPresence.Assets.LargeImageText;
                    _currentPresence.Assets.LargeImageKey = _originalPresence.Assets.LargeImageKey;
                    _largeImgBeingFetched = null;
                }
                else
                {
                    if (presenceData.LargeImage.AssetId is not null)
                    {
                        ThumbnailCacheEntry? entry = _thumbnailCache.FirstOrDefault(x => x.Id == presenceData.LargeImage.AssetId);

                        if (entry == null)
                        {
                            largeImgFetch = presenceData.LargeImage.AssetId;
                        }
                        else
                        {
                            _currentPresence.Assets.LargeImageKey = entry.Url;
                            _largeImgBeingFetched = null;
                        }
                    }

                    if (presenceData.LargeImage.HoverText is not null)
                        _currentPresence.Assets.LargeImageText = presenceData.LargeImage.HoverText;
                }
            }

            if (smallImgFetch != null)
                _smallImgBeingFetched = smallImgFetch;
            if (largeImgFetch != null)
                _largeImgBeingFetched = largeImgFetch;

            if (_smallImgBeingFetched != null || _largeImgBeingFetched != null)
            {
                _fetchThumbnailsToken = new CancellationTokenSource();

                // 闭包里不能读字段：Task 真正跑起来时可能已经被下一轮改掉了
                ulong? smallImg = _smallImgBeingFetched;
                ulong? largeImg = _largeImgBeingFetched;
                CancellationToken token = _fetchThumbnailsToken.Token;

                Task.Run(() => UpdatePresenceIconsAsync(smallImg, largeImg, implicitUpdate, token));
            }
        }

        public void SetVisibility(bool visible)
        {
            App.Logger.WriteLine("DiscordRichPresence::SetVisibility", $"Setting presence visibility ({visible})");

            _visible = visible;

            if (_visible)
            {
                UpdatePresence();
            }
            else
            {
                if (_clientStarted)
                    _rpcClient.ClearPresence();

                _arRpc?.Clear();
            }
        }

        /// <summary>
        /// 取游戏作者图标。群组走 groups/icons，个人作者走 avatar-headshot
        /// </summary>
        private async Task<string?> GetCreatorIconAsync(GameCreator? creator)
        {
            const string LOG_IDENT = "DiscordRichPresence::GetCreatorIcon";

            if (creator is null || creator.Id <= 0)
                return null;

            if (_creatorIconCache.TryGetValue(creator.Id, out string? cached) && !String.IsNullOrEmpty(cached))
                return cached;

            string url = String.Equals(creator.Type, "Group", StringComparison.OrdinalIgnoreCase)
                ? $"https://thumbnails.roblox.com/v1/groups/icons?groupIds={creator.Id}&size=150x150&format=Png&isCircular=false"
                : $"https://thumbnails.roblox.com/v1/users/avatar-headshot?userIds={creator.Id}&size=150x150&format=Png&isCircular=false";

            try
            {
                var response = await Http.GetJson<ApiArrayResponse<ThumbnailResponse>>(url);
                string? imageUrl = response?.Data?.FirstOrDefault()?.ImageUrl;

                // 失败不写缓存，下次进游戏还能再试
                if (!String.IsNullOrEmpty(imageUrl))
                    _creatorIconCache[creator.Id] = imageUrl;

                return imageUrl;
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
                return null;
            }
        }

        /// <summary>
        /// 没进游戏时的状态：大图启动器图标，小图当前登录账号的头像
        /// </summary>
        private async Task SetLauncherPresenceAsync(int generation)
        {
            const string LOG_IDENT = "DiscordRichPresence::SetLauncherPresence";

            string smallImage = "";
            string smallImageText = "";

            try
            {
                AccountSnapshot? account = CurrentAccount.ReadLocal();

                if (account is not null && account.UserId > 0)
                {
                    var userDetails = await UserDetails.Fetch(account.UserId);

                    smallImage = userDetails.Thumbnail.ImageUrl ?? "";
                    smallImageText = $"{userDetails.Data.DisplayName} (@{userDetails.Data.Name})";
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteException(LOG_IDENT, ex);
            }

            // 取头像这段时间里可能已经进游戏了，那就让游戏状态接手
            if (generation != _presenceGeneration || _activityWatcher?.InGame == true)
                return;

            _currentPresence = new DiscordRPC.RichPresence
            {
                Details = "In the Roblox app",
                State = "Not in a game",
                Assets = new Assets
                {
                    LargeImageKey = LauncherIconUrl,
                    LargeImageText = App.ProjectName,
                    SmallImageKey = smallImage,
                    SmallImageText = smallImageText
                }
            };

            _originalPresence = _currentPresence.Clone();

            UpdatePresence();
        }

        public async Task<bool> SetCurrentGame()
        {
            const string LOG_IDENT = "DiscordRichPresence::SetCurrentGame";

            // 进游戏和退游戏会并发触发，只让最后一次算出来的结果生效
            int generation = ++_presenceGeneration;

            // 关掉状态功能就不查游戏资料，也不推
            if (!App.Settings.Prop.UseDiscordRichPresence)
            {
                _currentPresence = _originalPresence = null;
                _messageQueue.Clear();

                UpdatePresence();
                return true;
            }

            if (_activityWatcher?.InGame != true)
            {
                App.Logger.WriteLine(LOG_IDENT, "Not in game, showing launcher presence");

                _messageQueue.Clear();

                await SetLauncherPresenceAsync(generation);

                return true;
            }

            var activity = _activityWatcher!.Data;
            long placeId = activity.PlaceId;

            App.Logger.WriteLine(LOG_IDENT, $"Setting presence for Place ID {placeId}");

            // preserve time spent playing if we're teleporting between places in the same universe
            var timeStarted = activity.TimeJoined;

            if (activity.RootActivity is not null)
                timeStarted = activity.RootActivity.TimeJoined;

            if (activity.UniverseDetails is null)
            {
                try
                {
                    await UniverseDetails.FetchSingle(activity.UniverseId);
                }
                catch (Exception ex)
                {
                    App.Logger.WriteException(LOG_IDENT, ex);
                    Frontend.ShowMessageBox($"{Strings.ActivityWatcher_RichPresenceLoadFailed}\n\n{ex.Message}", MessageBoxImage.Warning);
                    return false;
                }

                activity.UniverseDetails = UniverseDetails.LoadFromCache(activity.UniverseId);
            }

            var universeDetails = activity.UniverseDetails!;

            // 大图固定是游戏封面，小图分两种：开了「显示 Roblox 账户」放自己的头像，
            // 没开就放作者头像，群组游戏放群组图标
            string largeImage = universeDetails.Thumbnail.ImageUrl ?? "";
            string smallImage = "";
            string smallImageText = "";

            if (App.Settings.Prop.ShowAccountOnRichPresence && activity.UserId > 0)
            {
                try
                {
                    var userDetails = await UserDetails.Fetch(activity.UserId);

                    smallImage = userDetails.Thumbnail.ImageUrl ?? "";
                    smallImageText = $"{userDetails.Data.DisplayName} (@{userDetails.Data.Name})";
                }
                catch (Exception ex)
                {
                    App.Logger.WriteException(LOG_IDENT, ex);
                }
            }

            if (String.IsNullOrEmpty(smallImage))
            {
                smallImage = await GetCreatorIconAsync(universeDetails.Data.Creator) ?? "";
                smallImageText = universeDetails.Data.Creator.Name;
            }

            if (generation != _presenceGeneration || _activityWatcher?.InGame != true || placeId != activity.PlaceId)
            {
                App.Logger.WriteLine(LOG_IDENT, "Aborting presence set because game activity has changed");
                return false;
            }

            string status = activity.ServerType switch
            {
                ServerType.Private => "In a private server",
                ServerType.Reserved => "In a reserved server",
                _ => $"by {universeDetails.Data.Creator.Name}" + (universeDetails.Data.Creator.HasVerifiedBadge ? " ☑️" : ""),
            };

            string universeName = universeDetails.Data.Name;

            if (universeName.Length < 2)
                universeName = $"{universeName}\x2800\x2800\x2800";

            _currentPresence = new DiscordRPC.RichPresence
            {
                Details = universeName,
                State = status,
                Timestamps = new Timestamps { Start = timeStarted.ToUniversalTime() },
                Buttons = GetButtons(),
                Assets = new Assets
                {
                    LargeImageKey = largeImage,
                    LargeImageText = universeDetails.Data.Name,
                    SmallImageKey = smallImage,
                    SmallImageText = smallImageText
                }
            };

            // this is used for configuration from BloxstrapRPC
            _originalPresence = _currentPresence.Clone();

            while (_messageQueue.Any())
            {
                App.Logger.WriteLine(LOG_IDENT, "Processing queued messages");
                ProcessRPCMessage(_messageQueue.Dequeue(), false);
            }
            
            UpdatePresence();

            return true;
        }

        public Button[] GetButtons()
        {
            var buttons = new List<Button>();

            // 没有游戏跟踪就没有 PlaceId，按钮全跳过
            if (_activityWatcher is null)
                return buttons.ToArray();

            var data = _activityWatcher.Data;

            if (!App.Settings.Prop.HideRPCButtons)
            {
                bool show = false;

                if (data.ServerType == ServerType.Public)
                    show = true;
                else if (data.ServerType == ServerType.Private && !String.IsNullOrEmpty(data.AccessCode))
                    show = true;
                else if (data.ServerType == ServerType.Reserved && !String.IsNullOrEmpty(data.RPCLaunchData))
                    show = true;

                if (show)
                {
                    buttons.Add(new Button
                    {
                        Label = "Join server",
                        Url = data.GetInviteDeeplink()
                    });
                }
            }

            buttons.Add(new Button
            {
                Label = "See game page",
                Url = $"https://www.roblox.com/games/{data.PlaceId}"
            });

            return buttons.ToArray();
        }

        public void UpdatePresence()
        {
            const string LOG_IDENT = "DiscordRichPresence::UpdatePresence";

            // 关了「显示游戏活动」就清掉状态，开关立刻生效
            if (!App.Settings.Prop.UseDiscordRichPresence)
            {
                if (_clientStarted)
                    _rpcClient.ClearPresence();

                _arRpc?.Clear();
                return;
            }

            StartClient();

            // 每次推状态对齐一次开关
            SyncArRpcBridge();

            if (_currentPresence is null)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Presence is empty, clearing");
                _rpcClient.ClearPresence();
                _arRpc?.Clear();
                return;
            }

            App.Logger.WriteLine(LOG_IDENT, $"Updating presence");

            if (_visible)
            {
                _rpcClient.SetPresence(_currentPresence);

                // 桌面版和网页版各推各的，一边失败不影响另一边
                _arRpc?.Publish(_currentPresence);
            }
        }

        /// <summary>
        /// 网页版 Discord 没有本地 IPC 管道。开关打开时在 1337 上起一个 arRPC 兼容的桥，
        /// 浏览器装了插件才能显示状态；关掉立刻释放端口
        /// </summary>
        private void SyncArRpcBridge()
        {
            const string LOG_IDENT = "DiscordRichPresence::SyncArRpcBridge";

            bool wanted = App.Settings.Prop.UseArRpcBridge;

            if (wanted == (_arRpc is not null))
                return;

            if (wanted)
            {
                _arRpc = new ArRpcBridge();
                App.Logger.WriteLine(LOG_IDENT, $"Web bridge enabled ({_arRpc.ClientCount} clients)");
            }
            else
            {
                _arRpc?.Dispose();
                _arRpc = null;
                App.Logger.WriteLine(LOG_IDENT, "Web bridge disabled");
            }
        }

        public void Dispose()
        {
            App.Logger.WriteLine("DiscordRichPresence::Dispose", "Cleaning up Discord RPC and Presence");

            if (_clientStarted)
                _rpcClient.ClearPresence();

            _rpcClient.Dispose();
            _arRpc?.Dispose();

            if (Current == this)
                Current = null;

            GC.SuppressFinalize(this);
        }
    }
}
