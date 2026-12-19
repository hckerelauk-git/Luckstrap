using System.Media;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

using Windows.Win32;
using Windows.Win32.Foundation;

using Bloxstrap.Integrations;

namespace Bloxstrap.UI.Elements.Dialogs
{
    // hmm... do i use MVVM for this?
    // this is entirely static, so i think im fine without it, and this way is just so much more efficient

    /// <summary>
    /// Interaction logic for ExceptionDialog.xaml
    /// </summary>
    public partial class ExceptionDialog
    {
        const int MAX_GITHUB_URL_LENGTH = 8192;

        private readonly string _payload;

        public ExceptionDialog(Exception exception, CrashReport? report = null, string? reportPath = null)
        {
            InitializeComponent();
            AddException(exception);

            if (!App.Logger.Initialized)
                LocateLogFileButton.Content = Strings.Dialog_Exception_CopyLogContents;

            string repoUrl = $"https://github.com/{App.ProjectRepository}";
            string wikiUrl = $"{repoUrl}/wiki";

            // 有崩溃报告就带报告（已经脱敏、截过日志尾巴），没有就退回完整日志
            _payload = report?.ToText() ?? App.Logger.AsDocument;

            string title = report?.Title ?? $"[BUG] {exception.GetType()}: {exception.Message}";
            string issueUrl = CrashReporter.BuildIssueUrl(
                App.ProjectRepository,
                title,
                _payload,
                App.Version,
                maxLength: MAX_GITHUB_URL_LENGTH);

            string helpMessage = String.Format(Strings.Dialog_Exception_Info_2, wikiUrl, issueUrl);

            if (!App.IsActionBuild && !App.BuildMetadata.Machine.Contains("pizzaboxer", StringComparison.Ordinal))
                helpMessage = String.Format(Strings.Dialog_Exception_Info_2_Alt, wikiUrl);

            HelpMessageMDTextBlock.MarkdownText = helpMessage;
            VersionText.Text = String.Format(Strings.Dialog_Exception_Version, App.Version);

            if (!String.IsNullOrEmpty(reportPath))
            {
                CrashReportPathText.Text = String.Format(Strings.Dialog_Exception_ReportSaved, reportPath);
                CrashReportPathText.Visibility = Visibility.Visible;
            }

            ReportExceptionButton.Click += (_, _) => Utilities.ShellExecute(issueUrl);

            CopyReportButton.Click += delegate
            {
                try
                {
                    Clipboard.SetDataObject(_payload);
                    CopyReportButton.Content = Strings.Dlg_119;
                }
                catch
                {
                    CopyReportButton.Content = Strings.Dlg_121;
                }

                // 过两秒把按钮文字还原，让用户知道还能再点
                var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                timer.Tick += (_, _) =>
                {
                    timer.Stop();
                    CopyReportButton.Content = Strings.Dialog_Exception_CopyReport;
                };
                timer.Start();
            };

            LocateLogFileButton.Click += delegate
            {
                if (App.Logger.Initialized && !String.IsNullOrEmpty(App.Logger.FileLocation))
                    Utilities.ShellExecute(App.Logger.FileLocation);
                else
                    Clipboard.SetDataObject(App.Logger.AsDocument);
            };

            CloseButton.Click += delegate
            {
                Close();
            };

            SystemSounds.Hand.Play();

            Loaded += delegate
            {
                IntPtr hWnd = new WindowInteropHelper(this).Handle;
                PInvoke.FlashWindow((HWND)hWnd, true);
            };
        }

        private void AddException(Exception exception, bool inner = false)
        {
            if (!inner)
                ErrorRichTextBox.Selection.Text = $"{exception.GetType()}: {exception.Message}";

            if (exception.InnerException is null)
                return;

            ErrorRichTextBox.Selection.Text += $"\n\n[Inner Exception]\n{exception.InnerException.GetType()}: {exception.InnerException.Message}";

            AddException(exception.InnerException, true);
        }
    }
}
