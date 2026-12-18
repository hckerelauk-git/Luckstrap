using System.Windows;
using System.Windows.Input;
using Bloxstrap.UI.Elements.Settings;
using CommunityToolkit.Mvvm.Input;
using ICSharpCode.SharpZipLib.Zip;
using Microsoft.Win32;

namespace Bloxstrap.UI.ViewModels.Settings
{
    public class BloxstrapViewModel : NotifyPropertyChangedViewModel
    {
        public WebEnvironment[] WebEnvironments => Enum.GetValues<WebEnvironment>();

        public bool UpdateCheckingEnabled
        {
            get => App.Settings.Prop.CheckForUpdates;
            set => App.Settings.Prop.CheckForUpdates = value;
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
                App.Settings.Save();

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

            using var outputStream = File.OpenWrite(dialog.FileName);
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
