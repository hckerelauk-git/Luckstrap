using System.Windows;
using System.Windows.Input;
using Bloxstrap.UI.Elements.About;
using CommunityToolkit.Mvvm.Input;

namespace Bloxstrap.UI.ViewModels.Settings
{
    public class MainWindowViewModel : NotifyPropertyChangedViewModel
    {
        public ICommand OpenAboutCommand => new RelayCommand(OpenAbout);

        public ICommand OpenHubGamesCommand => new RelayCommand(() => OpenHub("games"));

        public ICommand OpenHubServersCommand => new RelayCommand(() => OpenHub("servers"));

        public ICommand OpenHubAccountsCommand => new RelayCommand(() => OpenHub("accounts"));

        public ICommand OpenHubFriendsCommand => new RelayCommand(() => OpenHub("friends"));
        
        public ICommand SaveSettingsCommand => new RelayCommand(SaveSettings);
        
        public ICommand CloseWindowCommand => new RelayCommand(CloseWindow);

        public EventHandler? RequestSaveNoticeEvent;
        
        public EventHandler? RequestCloseWindowEvent;

        public bool TestModeEnabled
        {
            get => App.LaunchSettings.TestModeFlag.Active;
            set
            {
                if (value)
                {
                    var result = Frontend.ShowMessageBox(Strings.Menu_TestMode_Prompt, MessageBoxImage.Information, MessageBoxButton.YesNo);

                    if (result != MessageBoxResult.Yes)
                        return;
                }

                App.LaunchSettings.TestModeFlag.Active = value;
            }
        }

        private void OpenAbout() => new MainWindow().ShowDialog();

        private void OpenHub(string tag)
            => Bloxstrap.UI.Elements.Settings.HubWindow.Open(tag);

        private void CloseWindow() => RequestCloseWindowEvent?.Invoke(this, EventArgs.Empty);

        private void SaveSettings()
        {
            const string LOG_IDENT = "MainWindowViewModel::SaveSettings";

            App.Settings.Save();
            App.State.Save();
            App.FastFlags.Save();

            foreach (var pair in App.PendingSettingTasks)
            {
                var task = pair.Value;

                if (task.Changed)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Executing pending task '{task}'");
                    task.Execute();
                }
            }

            App.PendingSettingTasks.Clear();

            // Discord 的两个开关改完立刻按新配置重推一次状态
            if (Integrations.DiscordRichPresence.Current is not null)
                _ = Integrations.DiscordRichPresence.Current.SetCurrentGame();

            RequestSaveNoticeEvent?.Invoke(this, EventArgs.Empty);
        }
    }
}
