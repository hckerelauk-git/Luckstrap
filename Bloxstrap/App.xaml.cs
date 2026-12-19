using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Shell;
using System.Windows.Threading;

using Microsoft.Win32;

namespace Bloxstrap
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
#if QA_BUILD
        public const string ProjectName = "Luckstrap QA";
#else
        public const string ProjectName = "Luckstrap";
#endif
        public const string ProjectOwner = "Luckstrap";

        // 我们自己的仓库
        public const string ProjectRepository = "hckerelauk-git/Luckstrap";

        // 上游仓库。排错用的 wiki 还在那边，内容对 Luckstrap 同样适用，所以帮助链接继续指过去
        public const string UpstreamRepository = "bloxstraplabs/bloxstrap";

        // 自更新查的仓库，跟 ProjectRepository 是同一个。单独起个名字是为了让调用点读起来知道用途
        public const string UpdateRepository = ProjectRepository;

        public const string ProjectDownloadLink = "https://github.com/hckerelauk-git/Luckstrap/releases";
        public const string ProjectHelpLink = "https://github.com/hckerelauk-git/Luckstrap/wiki";
        public const string ProjectSupportLink = "https://github.com/hckerelauk-git/Luckstrap/issues/new";

        /// <summary>
        /// GitHub 国内直连基本是几 KB/s，检查更新和下载更新包都先过镜像。
        /// 这些就是 Edge 上「GitHub 下载加速」那类扩展背后用的站，用法是在原地址前面拼前缀。
        /// 按顺序试，全挂了再回退直连。
        /// </summary>
        public static readonly string[] GithubMirrors = new[]
        {
            "https://ghproxy.net/",
            // gh-proxy 对 release 页面返回自己的落地页，里面没有 tag，
            // 排最后，前面挂了才轮到它
            "https://gh-proxy.com/"
        };

        /// <summary>
        /// 下载 exe 用的是 /releases/download/ 路径，跟检查更新打的 release 页面不是一回事。
        /// 二进制单独排一遍顺序，这两个都实测能代理大文件。
        /// （ghfast.top 已经死了，留着只会让每次检查白等 15 秒超时）
        /// </summary>
        public static readonly string[] GithubDownloadMirrors = new[]
        {
            "https://ghproxy.net/",
            "https://gh-proxy.com/"
        };

        // 数据目录名，跟原版 Bloxstrap 隔离开，避免互相覆盖配置
        public const string ProjectDataFolder = "Luckstrap";

        public const string RobloxPlayerAppName = "RobloxPlayerBeta";
        public const string RobloxStudioAppName = "RobloxStudioBeta";

        // simple shorthand for extremely frequently used and long string - this goes under HKCU
        public const string UninstallKey = $@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{ProjectName}";

        public static LaunchSettings LaunchSettings { get; private set; } = null!;

        public static BuildMetadataAttribute BuildMetadata = Assembly.GetExecutingAssembly().GetCustomAttribute<BuildMetadataAttribute>()!;

        // 3.1 这种两位版本号不该显示成 3.1.0，Build 为 0 就不带第三位
        public static string Version = GetVersionString();

        /// <summary>
        /// 构建时写进程序集的发行形态：full / lite / full-compressed / lite-folder。
        /// 自更新按这个值选择产物
        /// </summary>
        public static string Variant = GetVariant();

        /// <summary>
        /// 自更新要下载的 release 产物名，按构建时写进程序集的发行形态选
        /// </summary>
        public static string UpdateAssetName => Integrations.UpdateService.GetAssetName(Variant);

        private static string GetVariant()
        {
            var attr = Assembly.GetExecutingAssembly()
                .GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(x => x.Key == "LuckstrapVariant");

            return String.IsNullOrEmpty(attr?.Value) ? "full-compressed" : attr!.Value!;
        }

        private static string GetVersionString()
        {
            System.Version? version = Assembly.GetExecutingAssembly().GetName().Version;

            if (version is null)
                return "0.0";

            return version.Build > 0
                ? $"{version.Major}.{version.Minor}.{version.Build}"
                : $"{version.Major}.{version.Minor}";
        }

        public static Bootstrapper? Bootstrapper { get; set; } = null!;

        public static bool IsActionBuild => !String.IsNullOrEmpty(BuildMetadata.CommitRef);

        public static bool IsProductionBuild => IsActionBuild && BuildMetadata.CommitRef.StartsWith("tag", StringComparison.Ordinal);

        public static bool IsStudioVisible => !String.IsNullOrEmpty(App.RobloxState.Prop.Studio.VersionGuid);

        public static readonly Logger Logger = new();

        public static readonly Dictionary<string, BaseTask> PendingSettingTasks = new();

        public static readonly JsonManager<Settings> Settings = new();

        public static readonly JsonManager<State> State = new();

        public static readonly JsonManager<RobloxState> RobloxState = new();

        public static readonly FastFlagManager FastFlags = new();

        public static readonly HttpClient HttpClient = new(
            new HttpClientLoggingHandler(
                new HttpClientHandler
                {
                    AutomaticDecompression = DecompressionMethods.All,

                    // 这里所有要登录态的请求都是自己往头上塞 Cookie。
                    // 处理器默认开着 Cookie 容器，会把手工设的 Cookie 头换成容器里那份（空的），
                    // 结果就是带着 cookie 发出去变成没带，接口一律 401/403
                    UseCookies = false,

                    // 用系统默认协议版本时，客户端可能去试 TLS 1.3 或者 HTTP/2，
                    // 碰上中间设备不支持就是「Received an unexpected EOF or 0 bytes from the transport stream」。
                    // 这里把协议钉死在 TLS 1.2/1.3，请求走 HTTP/1.1，握手就不会再协商出奇怪的结果
                    SslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13
                }
            )
        )
        {
            Timeout = TimeSpan.FromSeconds(30),
            DefaultRequestVersion = HttpVersion.Version11,
            DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower
        };

        /// <summary>
        /// 下载头像图片用。tr.rbxcdn.com 是 Akamai 的，DNS 里 IPv6 排在前面，
        /// 而这边的 IPv6 路由不通，HttpClient 会按顺序先连 IPv6 一直等到超时。
        /// 这条链路单独锁死 IPv4。
        /// </summary>
        public static readonly HttpClient ImageHttpClient = new(new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            ConnectCallback = async (context, cancellationToken) =>
            {
                IPAddress[] resolved = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host).ConfigureAwait(false);
                IPAddress[] addresses = resolved.Where(x => x.AddressFamily == AddressFamily.InterNetwork).ToArray();

                if (addresses.Length == 0)
                    throw new HttpRequestException($"没有 IPv4 地址：{context.DnsEndPoint.Host}");

                Exception? last = null;

                foreach (IPAddress address in addresses)
                {
                    var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)
                    {
                        NoDelay = true
                    };

                    try
                    {
                        await socket.ConnectAsync(
                            new IPEndPoint(address, context.DnsEndPoint.Port), cancellationToken).ConfigureAwait(false);

                        return new NetworkStream(socket, ownsSocket: true);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        socket.Dispose();
                        last = ex;
                    }
                }

                throw new HttpRequestException($"连接 {context.DnsEndPoint.Host} 失败", last);
            },
            SslOptions = new SslClientAuthenticationOptions
            {
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13
            }
        })
        {
            Timeout = TimeSpan.FromSeconds(15),
            DefaultRequestVersion = HttpVersion.Version11,
            DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower
        };

        private static bool _showingExceptionDialog = false;

        public static void Terminate(ErrorCode exitCode = ErrorCode.ERROR_SUCCESS)
        {
            int exitCodeNum = (int)exitCode;

            Logger.WriteLine("App::Terminate", $"Terminating with exit code {exitCodeNum} ({exitCode})");

            Logger.Dispose();

            Environment.Exit(exitCodeNum);
        }

        public static void SoftTerminate(ErrorCode exitCode = ErrorCode.ERROR_SUCCESS)
        {
            int exitCodeNum = (int)exitCode;

            Logger.WriteLine("App::SoftTerminate", $"Terminating with exit code {exitCodeNum} ({exitCode})");

            Logger.Dispose();

            Current.Dispatcher.Invoke(() => Current.Shutdown(exitCodeNum));
        }

        public static void FinalizeExceptionHandling(AggregateException ex)
        {
            foreach (var innerEx in ex.InnerExceptions)
                Logger.WriteException("App::FinalizeExceptionHandling", innerEx);

            FinalizeExceptionHandling(ex.GetBaseException(), false);
        }

        /// <summary>
        /// 把异常写成一份本地崩溃报告，返回报告和保存路径。设置里关掉了就返回 (null, null)。
        /// 这里本身就在异常处理流程里，任何情况下都不往外抛
        /// </summary>
        private static (Integrations.CrashReport? Report, string? Path) CaptureCrashReport(Exception ex, string source)
        {
            try
            {
                if (!Settings.Prop.SaveCrashReports)
                    return (null, null);

                var report = Integrations.CrashReporter.Capture(ex, source, Logger.History, Version, Variant);
                string? path = Integrations.CrashReporter.Write(report);

                Logger.WriteLine("App::CaptureCrashReport", path is null
                    ? "Failed to save crash report"
                    : $"Crash report saved to {path}");

                return (report, path);
            }
            catch
            {
                return (null, null);
            }
        }

        public static void FinalizeExceptionHandling(Exception ex, bool log = true)
        {
            if (log)
                Logger.WriteException("App::FinalizeExceptionHandling", ex);

            if (_showingExceptionDialog)
                return;

            _showingExceptionDialog = true;

            var (report, reportPath) = CaptureCrashReport(ex, "Fatal");

            SendLog();

            if (Bootstrapper?.Dialog != null)
            {
                if (Bootstrapper.Dialog.TaskbarProgressValue == 0)
                    Bootstrapper.Dialog.TaskbarProgressValue = 1; // make sure it's visible

                Bootstrapper.Dialog.TaskbarProgressState = TaskbarItemProgressState.Error;
            }

            Frontend.ShowExceptionDialog(ex, report, reportPath);

            Terminate(ErrorCode.ERROR_INSTALL_FAILURE);
        }

        public static async Task<GithubRelease?> GetLatestRelease()
        {
            const string LOG_IDENT = "App::GetLatestRelease";

            // api.github.com 那些镜像站不代理，只能打 releases/latest，
            // 让它跳到 /releases/tag/vX.Y.Z，再从页面里把 tag 抠出来。
            // 镜像按顺序试，最后才直连 —— 国内直连这一步基本会超时
            var sources = new List<string>(GithubMirrors) { "" };

            foreach (string prefix in sources)
            {
                string source = String.IsNullOrEmpty(prefix) ? "direct" : prefix;
                string url = $"{prefix}https://github.com/{UpdateRepository}/releases/latest";

                try
                {
                    // 每个源只等 12 秒。这里读的是一张几十 KB 的网页，
                    // 正常镜像一秒内就回；超过 12 秒基本可以判定这个源挂了，
                    // 没必要为了它把 HttpClient 那 30 秒耗光，四个源排下来就是两分钟
                    using var sourceTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));

                    using var response = await HttpClient.GetAsync(url, sourceTimeout.Token);

                    if (!response.IsSuccessStatusCode)
                    {
                        Logger.WriteLine(LOG_IDENT, $"{source} returned {(int)response.StatusCode}, trying next");
                        continue;
                    }

                    // 先看最终落在哪个地址。releases/latest 正常会 302 到 /releases/tag/vX.Y.Z，
                    // 镜像代理也是这个行为。比抠页面内容靠谱：release 页面是前端渲染的，
                    // 而且 gh-proxy 现在对页面地址直接返回它自己的落地页，里面根本没有 tag
                    string? tag = Integrations.UpdateService.ExtractTagFromUri(response.RequestMessage?.RequestUri);

                    if (tag is null)
                    {
                        string html = await response.Content.ReadAsStringAsync(sourceTimeout.Token);
                        tag = Integrations.UpdateService.ExtractLatestReleaseTag(html);
                    }

                    if (tag is null)
                    {
                        // 仓库还没有任何 release 时就是这个情况，页面里没有 tag 链接
                        Logger.WriteLine(LOG_IDENT, $"{source} page has no release tag, trying next");
                        continue;
                    }

                    Logger.WriteLine(LOG_IDENT, $"Latest release is {tag} (via {source})");

                    return new GithubRelease
                    {
                        TagName = tag,
                        Name = $"Luckstrap {tag}",
                        Body = String.Empty,
                        CreatedAt = String.Empty,
                        Assets = new List<GithubReleaseAsset>
                        {
                            new()
                            {
                                Name = UpdateAssetName,
                                BrowserDownloadUrl = Integrations.UpdateService.BuildDownloadUrl(UpdateRepository, tag, UpdateAssetName)
                            }
                        }
                    };
                }
                catch (Exception ex)
                {
                    Logger.WriteLine(LOG_IDENT, $"{source} failed, trying next");
                    Logger.WriteException(LOG_IDENT, ex);
                }
            }

            Logger.WriteLine(LOG_IDENT, "No release source reachable");
            return null;
        }

        // 上游的统计服务架在 bloxstraplabs.com 上，我们没自己的收集端。
        // 与其把用户数据往别人的服务器送，不如干脆不发，只写本地日志。
        // 方法签名保持原样，调用点不用动。
        public static void SendStat(string key, string value)
        {
            Logger.WriteLine("App::SendStat", $"{key}={value} (analytics disabled, not sent)");
        }

        public static void SendLog()
        {
            Logger.WriteLine("App::SendLog", "analytics disabled, log not sent");
        }

        public static void AssertWindowsOSVersion()
        {
            const string LOG_IDENT = "App::AssertWindowsOSVersion";

            int major = Environment.OSVersion.Version.Major;
            if (major < 10) // Windows 10 and newer only
            {
                Logger.WriteLine(LOG_IDENT, $"Detected unsupported Windows version ({Environment.OSVersion.Version}).");

                if (!LaunchSettings.QuietFlag.Active)
                    Frontend.ShowMessageBox(Strings.App_OSDeprecation_Win7_81, MessageBoxImage.Error);

                Terminate(ErrorCode.ERROR_INVALID_FUNCTION);
            }
        }

        private bool _showedCrashNotice = false;

        /// <summary>
        /// UI 线程上没接住的异常。记日志、写崩溃报告，第一次弹一个对话框告诉用户发生了什么，
        /// 然后吃掉异常，别让窗口直接消失。App.xaml 里的 DispatcherUnhandledException 指向这个方法
        /// </summary>
        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            const string LOG_IDENT = "App::DispatcherUnhandledException";

            try
            {
                Logger.WriteLine(LOG_IDENT, "Unhandled exception on the UI thread");
                Logger.WriteException(LOG_IDENT, e.Exception);

                var (report, reportPath) = CaptureCrashReport(e.Exception, "UI thread");

                // 一次会话只弹一次。连环异常（比如某个页面每次布局都炸）弹一堆窗口就没法用了
                if (!_showedCrashNotice)
                {
                    _showedCrashNotice = true;
                    Frontend.ShowExceptionDialog(e.Exception, report, reportPath);
                }
            }
            catch
            {
                // 记日志这一步再出错就没别的办法了，别在异常处理里再抛
            }

            e.Handled = true;
        }

        /// <summary>
        /// 后台 Task 抛了没人 await 的异常。不影响主流程，记一笔、留份报告就行
        /// </summary>
        private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            const string LOG_IDENT = "App::UnobservedTaskException";

            try
            {
                Logger.WriteException(LOG_IDENT, e.Exception);
                CaptureCrashReport(e.Exception.GetBaseException(), "Background task");
            }
            catch
            {
            }

            e.SetObserved();
        }

        /// <summary>
        /// 非 UI 线程上没人接的异常，CLR 马上要终止进程。来不及弹窗，只把报告写下来
        /// </summary>
        private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            const string LOG_IDENT = "App::DomainUnhandledException";

            try
            {
                Exception ex = e.ExceptionObject as Exception
                    ?? new Exception(e.ExceptionObject?.ToString() ?? "Unknown exception");

                Logger.WriteException(LOG_IDENT, ex);
                CaptureCrashReport(ex, "Unhandled");
                Logger.Dispose();
            }
            catch
            {
            }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            const string LOG_IDENT = "App::OnStartup";

            // 记一下各阶段耗时。以后有人反馈「启动慢」，看日志就知道卡在哪一步
            Stopwatch startupWatch = Stopwatch.StartNew();

            Locale.Initialize();

            base.OnStartup(e);

            // 全局兜底。UI 线程那一份挂在 App.xaml 的 DispatcherUnhandledException 上，
            // 这里补后台 Task 和 CLR 致命异常这两路
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
            AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;

            Logger.WriteLine(LOG_IDENT, $"Starting {ProjectName} v{Version}");

            string userAgent = $"{ProjectName}/{Version}";

            if (IsActionBuild)
            {
                Logger.WriteLine(LOG_IDENT, $"Compiled {BuildMetadata.Timestamp.ToFriendlyString()} from commit {BuildMetadata.CommitHash} ({BuildMetadata.CommitRef})");

                if (IsProductionBuild)
                    userAgent += $" (Production)";
                else
                    userAgent += $" (Artifact {BuildMetadata.CommitHash}, {BuildMetadata.CommitRef})";
            }
            else
            {
                Logger.WriteLine(LOG_IDENT, $"Compiled {BuildMetadata.Timestamp.ToFriendlyString()} from {BuildMetadata.Machine}");

#if QA_BUILD
                userAgent += " (QA)";
#else
                userAgent += $" (Build {Convert.ToBase64String(Encoding.UTF8.GetBytes(BuildMetadata.Machine))})";
#endif
            }

            Logger.WriteLine(LOG_IDENT, $"OSVersion: {Environment.OSVersion}");

            Logger.WriteLine(LOG_IDENT, $"Loaded from {Paths.Process}");
            Logger.WriteLine(LOG_IDENT, $"Temp path is {Paths.Temp}");
            Logger.WriteLine(LOG_IDENT, $"WindowsStartMenu path is {Paths.WindowsStartMenu}");

            // To customize application configuration such as set high DPI settings or default font,
            // see https://aka.ms/applicationconfiguration.
            ApplicationConfiguration.Initialize();

            HttpClient.Timeout = TimeSpan.FromSeconds(30);
            HttpClient.DefaultRequestHeaders.Add("User-Agent", userAgent);

            LaunchSettings = new LaunchSettings(e.Args);

            // installation check begins here
            using var uninstallKey = Registry.CurrentUser.OpenSubKey(UninstallKey);
            string? installLocation = null;
            bool fixInstallLocation = false;
            
            if (uninstallKey?.GetValue("InstallLocation") is string value)
            {
                if (Directory.Exists(value))
                {
                    installLocation = value;
                }
                else
                {
                    // check if user profile folder has been renamed
                    var match = Regex.Match(value, @"^[a-zA-Z]:\\Users\\([^\\]+)", RegexOptions.IgnoreCase);

                    if (match.Success)
                    {
                        string newLocation = value.Replace(match.Value, Paths.UserProfile, StringComparison.InvariantCultureIgnoreCase);

                        if (Directory.Exists(newLocation))
                        {
                            installLocation = newLocation;
                            fixInstallLocation = true;
                        }
                    }
                }
            }

            // silently change install location if we detect a portable run
            if (installLocation is null && Directory.GetParent(Paths.Process)?.FullName is string processDir)
            {
                var files = Directory.GetFiles(processDir).Select(x => Path.GetFileName(x)).ToArray();

                // check if settings.json and state.json are the only files in the folder
                if (files.Length <= 3 && files.Contains("Settings.json") && files.Contains("State.json"))
                {
                    installLocation = processDir;
                    fixInstallLocation = true;
                }
            }

            if (fixInstallLocation && installLocation is not null)
            {
                var installer = new Installer
                {
                    InstallLocation = installLocation,
                    IsImplicitInstall = true
                };

                if (installer.CheckInstallLocation())
                {
                    Logger.WriteLine(LOG_IDENT, $"Changing install location to '{installLocation}'");
                    installer.DoInstall();
                }
                else
                {
                    // force reinstall
                    installLocation = null;
                }
            }

            if (installLocation is null)
            {
                Logger.Initialize(true);
                Logger.WriteLine(LOG_IDENT, "Not installed, launching the installer");
                AssertWindowsOSVersion(); // prevent new installs from unsupported operating systems
                LaunchHandler.LaunchInstaller();
            }
            else
            {
                Paths.Initialize(installLocation);

                Logger.WriteLine(LOG_IDENT, "Entering main logic");
                Logger.WriteLine(LOG_IDENT, $"Variant: {Variant}, update asset: {UpdateAssetName}");

                // ensure executable is in the install directory
                if (Paths.Process != Paths.Application && !File.Exists(Paths.Application))
                {
                    Logger.WriteLine(LOG_IDENT, "Copying to install directory");

                    // 多文件发布不能只搬 exe，依赖的 dll 会留在原目录
                    if (Variant == "lite-folder")
                        Utility.Filesystem.CopyPayloadFolder(Path.GetDirectoryName(Paths.Process) ?? "", Paths.Base);
                    else
                        File.Copy(Paths.Process, Paths.Application);
                }

                Logger.Initialize(LaunchSettings.UninstallFlag.Active);

                if (!Logger.Initialized && !Logger.NoWriteMode)
                {
                    Logger.WriteLine(LOG_IDENT, "Possible duplicate launch detected, terminating.");
                    Terminate();
                }

                Logger.WriteLine(LOG_IDENT, $"Framework ready in {startupWatch.ElapsedMilliseconds}ms");

                Settings.Load();
                State.Load();
                RobloxState.Load();
                FastFlags.Load();

                Logger.WriteLine(LOG_IDENT, $"Settings loaded in {startupWatch.ElapsedMilliseconds}ms");

                if (!Locale.SupportedLocales.ContainsKey(Settings.Prop.Locale))
                {
                    Settings.Prop.Locale = "nil";
                    Settings.Save();
                }

                Logger.WriteLine(LOG_IDENT, $"Developer mode: {Settings.Prop.DeveloperMode}");
                Logger.WriteLine(LOG_IDENT, $"Web environment: {Settings.Prop.WebEnvironment}");

                Locale.Set(Settings.Prop.Locale);

                if (!LaunchSettings.BypassUpdateCheck)
                    Installer.HandleUpgrade();

                Logger.WriteLine(LOG_IDENT, $"Startup complete in {startupWatch.ElapsedMilliseconds}ms, handing off to UI");

                LaunchHandler.ProcessLaunchArgs();
            }

            // you must *explicitly* call terminate when everything is done, it won't be called implicitly
            Logger.WriteLine(LOG_IDENT, "Startup finished");
        }
    }
}
