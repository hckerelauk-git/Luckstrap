using System.Windows;
using System.Windows.Input;
using Bloxstrap.Integrations;
using Bloxstrap.UI.Elements.Settings;
using CommunityToolkit.Mvvm.Input;
using ICSharpCode.SharpZipLib.Zip;
using Microsoft.Win32;

namespace Bloxstrap.UI.ViewModels.Settings
{
    public class BloxstrapViewModel : NotifyPropertyChangedViewModel
    {
        private readonly AsyncRelayCommand _checkNowCommand;
        private readonly RelayCommand _openCrashFolderCommand;

        public BloxstrapViewModel()
        {
            _checkNowCommand = new AsyncRelayCommand(CheckForUpdatesNow, () => !IsCheckingUpdates);
            _openCrashFolderCommand = new RelayCommand(OpenCrashFolder);

            // 初始状态显示当前版本，点了「立即检查」之后变成检查结果
            UpdateStatusText = String.Format(Strings.Menu_Bloxstrap_Version_Description, App.Version, App.Variant);
        }

        public WebEnvironment[] WebEnvironments => Enum.GetValues<WebEnvironment>();

        public bool UpdateCheckingEnabled
        {
            get => App.Settings.Prop.CheckForUpdates;
            set
            {
                if (App.Settings.Prop.CheckForUpdates == value)
                    return;

                App.Settings.Prop.CheckForUpdates = value;
                OnPropertyChanged(nameof(UpdateCheckingEnabled));
            }
        }

        // ── 手动检查更新 ──────────────────────────────────────────────

        public ICommand CheckNowCommand => _checkNowCommand;

        private string _updateStatusText = "";
        public string UpdateStatusText
        {
            get => _updateStatusText;
            private set
            {
                _updateStatusText = value;
                OnPropertyChanged(nameof(UpdateStatusText));
            }
        }

        private bool _isCheckingUpdates;
        public bool IsCheckingUpdates
        {
            get => _isCheckingUpdates;
            private set
            {
                _isCheckingUpdates = value;
                OnPropertyChanged(nameof(IsCheckingUpdates));
                _checkNowCommand.NotifyCanExecuteChanged();
            }
        }

        /// <summary>
        /// 只查不装：真正下载安装还是走下次启动时 Bootstrapper 的那条自动更新链路，
        /// 免得在设置窗口里跑到一半被用户关掉留下半截安装
        /// </summary>
        private async Task CheckForUpdatesNow()
        {
            const string LOG_IDENT = "BloxstrapViewModel::CheckForUpdatesNow";

            if (IsCheckingUpdates)
                return;

            IsCheckingUpdates = true;
            UpdateStatusText = Strings.Menu_Bloxstrap_Checking;

            try
            {
                App.Logger.WriteLine(LOG_IDENT, "Checking for updates manually");

                GithubRelease? release = await App.GetLatestRelease();

                if (release is null)
                {
                    App.Logger.WriteLine(LOG_IDENT, "No release source reachable");
                    UpdateStatusText = String.Format(Strings.Dialog_Connectivity_UnableToConnect, "GitHub");
                    return;
                }

                if (Utilities.CompareVersions(App.Version, release.TagName) != VersionComparison.LessThan)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Up to date ({App.Version} vs {release.TagName})");
                    UpdateStatusText = Strings.Menu_Bloxstrap_UpToDate;
                    return;
                }

                App.Logger.WriteLine(LOG_IDENT, $"Update available: {release.TagName}");

                UpdateStatusText = App.Settings.Prop.CheckForUpdates
                    ? String.Format(Strings.Menu_Bloxstrap_UpdateAvailable, release.TagName)
                    : String.Format(Strings.Menu_Bloxstrap_UpdateAvailableManual, release.TagName);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Update check failed");
                App.Logger.WriteException(LOG_IDENT, ex);
                UpdateStatusText = String.Format(Strings.Menu_Bloxstrap_UpdateCheckFailed, ex.Message);
            }
            finally
            {
                IsCheckingUpdates = false;
            }
        }

        // ── 崩溃报告 ──────────────────────────────────────────────────

        public bool SaveCrashReports
        {
            get => App.Settings.Prop.SaveCrashReports;
            set
            {
                if (App.Settings.Prop.SaveCrashReports == value)
                    return;

                App.Settings.Prop.SaveCrashReports = value;
                OnPropertyChanged(nameof(SaveCrashReports));
            }
        }

        public ICommand OpenCrashFolderCommand => _openCrashFolderCommand;

        private static void OpenCrashFolder()
        {
            const string LOG_IDENT = "BloxstrapViewModel::OpenCrashFolder";

            try
            {
                string directory = CrashReporter.GetReportDirectory();
                Directory.CreateDirectory(directory);
                Utilities.ShellExecute(directory);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Failed to open crash report folder");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        public bool? ShowFriends
        {
            get => App.Settings.Prop.ShowFriends;
            set
            {
                bool next = value == true;

                if (App.Settings.Prop.ShowFriends == next)
                    return;

                App.Settings.Prop.ShowFriends = next;
                // 这里不能顺手 Save()：会把其它页还没保存的改动一起写盘，快照还对不上

                foreach (Window window in Application.Current.Windows)
                {
                    if (window is MainWindow mw)
                        mw.RefreshFriendNav();
                }
            }
        }

        public bool AnalyticsEnabled
        {
            get => App.Settings.Prop.EnableAnalytics;
            set => App.Settings.Prop.EnableAnalytics = value;
        }

        public WebEnvironment WebEnvironment
        {
            get => App.Settings.Prop.WebEnvironment;
            set => App.Settings.Prop.WebEnvironment = value;
        }

        public Visibility WebEnvironmentVisibility => App.Settings.Prop.DeveloperMode ? Visibility.Visible : Visibility.Collapsed;

        // 顺序要和 ProcessPriorityOption 的枚举顺序一致
        public string[] ProcessPriorityOptions => new[]
        {
            Strings.Menu_Behaviour_ProcessPriority_High,
            Strings.Menu_Behaviour_ProcessPriority_AboveNormal,
            Strings.Menu_Behaviour_ProcessPriority_Normal,
            Strings.Menu_Behaviour_ProcessPriority_BelowNormal,
            Strings.Menu_Behaviour_ProcessPriority_Idle
        };

        public int ProcessPriorityIndex
        {
            get
            {
                int index = (int)App.Settings.Prop.ProcessPriority;

                // 配置文件里可能有旧版本或手改出来的非法值，越界就按正常处理
                if (index < 0 || index >= ProcessPriorityOptions.Length)
                    return (int)ProcessPriorityOption.Normal;

                return index;
            }
            set
            {
                if (value < 0 || value >= ProcessPriorityOptions.Length)
                    return;

                App.Settings.Prop.ProcessPriority = (ProcessPriorityOption)value;
            }
        }

        public bool ShouldExportConfig { get; set; } = true;

        public bool ShouldExportLogs { get; set; } = true;

        public ICommand ExportDataCommand => new RelayCommand(ExportData);

        private void ExportData()
        {
            string timestamp = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'");

            var dialog = new SaveFileDialog 
            { 
                FileName = $"Luckstrap-export-{timestamp}.zip",
                Filter = $"{Strings.FileTypes_ZipArchive}|*.zip" 
            };

            if (dialog.ShowDialog() != true)
                return;

            using var memStream = new MemoryStream();
            using var zipStream = new ZipOutputStream(memStream);

            if (ShouldExportConfig)
            {
                var files = new List<string>()
                {
                    App.Settings.FileLocation,
                    App.State.FileLocation,
                    App.FastFlags.FileLocation
                };

                AddFilesToZipStream(zipStream, files, "Config/");
            }

            if (ShouldExportLogs && Directory.Exists(Paths.Logs))
            {
                var files = Directory.GetFiles(Paths.Logs)
                    .Where(x => !x.Equals(App.Logger.FileLocation, StringComparison.OrdinalIgnoreCase));

                AddFilesToZipStream(zipStream, files, "Logs/");
            }

            zipStream.CloseEntry();
            zipStream.Finish();
            memStream.Position = 0;

            // File.OpenWrite 不会截断已有文件：覆盖同名旧包时新内容比旧内容短，尾部会残留旧数据，zip 直接损坏
            using var outputStream = File.Create(dialog.FileName);
            memStream.CopyTo(outputStream);

            Process.Start("explorer.exe", $"/select,\"{dialog.FileName}\"");
        }

        private void AddFilesToZipStream(ZipOutputStream zipStream, IEnumerable<string> files, string directory)
        {
            foreach (string file in files)
            {
                if (!File.Exists(file))
                    continue;

                var entry = new ZipEntry(directory + Path.GetFileName(file));
                entry.DateTime = DateTime.Now;

                zipStream.PutNextEntry(entry);

                using var fileStream = File.OpenRead(file);
                fileStream.CopyTo(zipStream);
            }
        }
    }
}
