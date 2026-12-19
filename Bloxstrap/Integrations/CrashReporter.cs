namespace Bloxstrap.Integrations
{
    /// <summary>
    /// 一次崩溃的现场记录。所有字段在 Capture 的时候就已经脱敏，ToText 直接拼给人看
    /// </summary>
    public class CrashReport
    {
        public DateTime TimestampUtc { get; init; } = DateTime.UtcNow;
        public string Source { get; init; } = "";
        public string ExceptionType { get; init; } = "";
        public string Message { get; init; } = "";
        public string StackTrace { get; init; } = "";
        public string InnerExceptions { get; init; } = "";
        public string Version { get; init; } = "";
        public string Variant { get; init; } = "";
        public string OSVersion { get; init; } = "";
        public string LogTail { get; init; } = "";

        public string FileName => $"crash-{TimestampUtc:yyyyMMdd-HHmmss}.txt";

        /// <summary>GitHub issue 标题用的单行摘要</summary>
        public string Title => $"[BUG] {ExceptionType}: {Message}".Replace("\r", " ").Replace("\n", " ");

        public string ToText()
        {
            var sb = new StringBuilder();

            sb.AppendLine("Luckstrap crash report");
            sb.AppendLine($"Time (UTC): {TimestampUtc:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"Source: {Source}");
            sb.AppendLine($"Version: {Version} ({Variant})");
            sb.AppendLine($"OS: {OSVersion}");
            sb.AppendLine($"Exception: {ExceptionType}: {Message}");

            if (!String.IsNullOrEmpty(InnerExceptions))
            {
                sb.AppendLine();
                sb.AppendLine("Inner exceptions:");
                sb.AppendLine(InnerExceptions);
            }

            if (!String.IsNullOrEmpty(StackTrace))
            {
                sb.AppendLine();
                sb.AppendLine("Stack trace:");
                sb.AppendLine(StackTrace);
            }

            if (!String.IsNullOrEmpty(LogTail))
            {
                sb.AppendLine();
                sb.AppendLine("Recent log:");
                sb.AppendLine(LogTail);
            }

            return sb.ToString();
        }
    }

    /// <summary>
    /// 崩溃上报（本地）。出异常时把现场写成一份文本报告，存到 Logs/Crashes 目录；
    /// 用户可以在崩溃对话框里复制报告，或者带着报告一键去 GitHub 开 issue。
    /// 不会自动上传任何东西，报告在用户点「Report」之前只待在这台电脑上
    /// </summary>
    public static class CrashReporter
    {
        /// <summary>最多保留多少份报告，多的按时间从旧到新删</summary>
        public const int MaxReportsKept = 20;

        /// <summary>GitHub 的 URL 上限是 8KB 左右，留点余量</summary>
        public const int MaxIssueUrlLength = 8000;

        /// <summary>日志只带最后这么多行，前面几千行对定位问题没帮助，只会把 URL 撑爆</summary>
        public const int LogTailLines = 60;

        private const string Redacted = "<redacted>";

        // .ROBLOSECURITY=<cookie>，可能带前导点
        private static readonly Regex CookieValueRegex = new(
            @"(?i)(\.?ROBLOSECURITY\s*=\s*)[^\s;,""']+", RegexOptions.Compiled);

        // 整行的 Cookie / Authorization 头。HTTP 日志里出现过这些
        private static readonly Regex HeaderLineRegex = new(
            @"(?im)^(\s*(?:Cookie|Set-Cookie|Authorization|Proxy-Authorization)\s*:\s*).+$", RegexOptions.Compiled);

        // 常见键值对形式的凭据：password=xxx、password: xxx、"token": "xxx"、ticket=xxx。
        // 第二组是可选的后引号（JSON 里 key 和冒号之间隔着一个 "），第三组是分隔符加可选的前引号
        private static readonly Regex KeyValueSecretRegex = new(
            @"(?i)\b(password|passwd|pwd|token|access_token|refresh_token|secret|sessionId|ticket)\b(""?)(\s*[:=]\s*""?)[^\s&"",;]+",
            RegexOptions.Compiled);

        /// <summary>
        /// 把文本里可能带着的凭据抹掉。日志里最危险的是 Roblox 的登录 cookie，
        /// 其次是各种 HTTP 头和 URL 参数里的 token
        /// </summary>
        public static string Redact(string? text)
        {
            if (String.IsNullOrEmpty(text))
                return String.Empty;

            string result = CookieValueRegex.Replace(text, "$1" + Redacted);
            result = HeaderLineRegex.Replace(result, "$1" + Redacted);
            result = KeyValueSecretRegex.Replace(result, "$1$2$3" + Redacted);
            return result;
        }

        public static CrashReport Capture(
            Exception exception,
            string source,
            IEnumerable<string>? logLines = null,
            string version = "",
            string variant = "",
            DateTime? timestampUtc = null)
        {
            var inner = new StringBuilder();

            for (Exception? e = exception.InnerException; e is not null; e = e.InnerException)
                inner.AppendLine($"{e.GetType().FullName}: {Redact(e.Message)}");

            string tail = "";

            if (logLines is not null)
            {
                List<string> all = logLines as List<string> ?? logLines.ToList();
                int start = Math.Max(0, all.Count - LogTailLines);

                tail = String.Join(Environment.NewLine,
                    all.Skip(start).Select(Redact));
            }

            return new CrashReport
            {
                TimestampUtc = timestampUtc ?? DateTime.UtcNow,
                Source = source,
                ExceptionType = exception.GetType().FullName ?? exception.GetType().Name,
                Message = Redact(exception.Message),
                StackTrace = Redact(exception.StackTrace),
                InnerExceptions = inner.ToString().TrimEnd(),
                Version = version,
                Variant = variant,
                OSVersion = Environment.OSVersion.ToString(),
                LogTail = tail
            };
        }

        /// <summary>
        /// 报告目录。和日志放一起；Paths 还没初始化（启动早期就崩了）时退回 LocalAppData 下的固定位置，
        /// 保证任何阶段崩溃都能把报告写出来
        /// </summary>
        public static string GetReportDirectory()
        {
            string logs = Paths.Initialized
                ? Paths.Logs
                : Path.Combine(Paths.LocalAppData, App.ProjectName, "Logs");

            return Path.Combine(logs, "Crashes");
        }

        /// <summary>写报告，返回文件路径。写失败返回 null，绝不在异常处理流程里再抛</summary>
        public static string? Write(CrashReport report, string? directory = null)
        {
            try
            {
                directory ??= GetReportDirectory();
                Directory.CreateDirectory(directory);

                string path = Path.Combine(directory, report.FileName);
                int suffix = 2;

                while (File.Exists(path))
                    path = Path.Combine(directory, $"crash-{report.TimestampUtc:yyyyMMdd-HHmmss}-{suffix++}.txt");

                File.WriteAllText(path, report.ToText(), new UTF8Encoding(false));
                CleanupOldReports(directory);

                return path;
            }
            catch
            {
                return null;
            }
        }

        public static void CleanupOldReports(string directory, int keep = MaxReportsKept)
        {
            try
            {
                if (!Directory.Exists(directory))
                    return;

                List<FileInfo> files = new DirectoryInfo(directory)
                    .GetFiles("crash-*.txt")
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .ThenByDescending(f => f.Name, StringComparer.Ordinal)
                    .ToList();

                foreach (FileInfo file in files.Skip(Math.Max(keep, 1)))
                {
                    try
                    {
                        file.Delete();
                    }
                    catch
                    {
                        // 单个文件删不掉不影响其它
                    }
                }
            }
            catch
            {
                // 清理失败无所谓
            }
        }

        /// <summary>
        /// 拼 GitHub issue 的预填链接。模板是 bug_report.yaml，字段 id 对应 version 和 log。
        /// 报告太长塞不进 URL 时按能放下的最大长度截断，保证链接永远能打开
        /// </summary>
        public static string BuildIssueUrl(
            string repository,
            string title,
            string? report,
            string? version = null,
            string template = "bug_report.yaml",
            int maxLength = MaxIssueUrlLength)
        {
            string baseUrl = $"https://github.com/{repository}/issues/new";
            string query = $"template={template}&title={Uri.EscapeDataString(title ?? "")}";

            if (!String.IsNullOrEmpty(version))
                query += $"&version={Uri.EscapeDataString(version)}";

            string prefix = $"{baseUrl}?{query}&log=";

            // 连空报告都放不下就别带 log 了
            if (prefix.Length > maxLength)
                return $"{baseUrl}?{query}";

            string text = report ?? "";
            string full = prefix + Uri.EscapeDataString(text);

            if (full.Length <= maxLength)
                return full;

            // 二分找能放下的最长前缀。编码后长度不是线性的（中文一个字编成 9 个字符），只能试
            int low = 0;
            int high = text.Length;
            int best = 0;

            while (low <= high)
            {
                int mid = (low + high) / 2;
                string candidate = prefix + Uri.EscapeDataString(text[..mid]);

                if (candidate.Length <= maxLength)
                {
                    best = mid;
                    low = mid + 1;
                }
                else
                {
                    high = mid - 1;
                }
            }

            return prefix + Uri.EscapeDataString(text[..best]);
        }
    }
}
