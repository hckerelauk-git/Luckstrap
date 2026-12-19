using System.IO;
using System.Text;

using Bloxstrap.Integrations;

using Xunit;

namespace Bloxstrap.Tests;

public class CrashReporterTests : IDisposable
{
    private readonly string _tempDir;

    public CrashReporterTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "luckstrap-crash-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_tempDir, true);
        }
        catch
        {
        }
    }

    // ── 脱敏 ──────────────────────────────────────────────────────────

    [Fact]
    public void Redact_RemovesRobloxCookieValue()
    {
        string input = "Request headers: .ROBLOSECURITY=ABCdef123456-secret; path=/; domain=.roblox.com";
        string output = CrashReporter.Redact(input);

        Assert.DoesNotContain("ABCdef123456-secret", output);
        Assert.Contains(".ROBLOSECURITY=<redacted>", output);
        Assert.Contains("path=/", output);
    }

    [Fact]
    public void Redact_RemovesCookieAndAuthorizationHeaders()
    {
        string input = "Cookie: .ROBLOSECURITY=secret1; other=2\r\nAuthorization: Bearer abc.def.ghi\r\nX-Other: fine";
        string output = CrashReporter.Redact(input);

        Assert.DoesNotContain("secret1", output);
        Assert.DoesNotContain("abc.def.ghi", output);
        Assert.Contains("Cookie: <redacted>", output);
        Assert.Contains("Authorization: <redacted>", output);
        // 无关的头不能误伤
        Assert.Contains("X-Other: fine", output);
    }

    [Fact]
    public void Redact_RemovesKeyValueSecrets()
    {
        string input = "URL: https://example.com/api?password=hunter2&user=bob&token=tok123&ticket=TICKET999";
        string output = CrashReporter.Redact(input);

        Assert.DoesNotContain("hunter2", output);
        Assert.DoesNotContain("tok123", output);
        Assert.DoesNotContain("TICKET999", output);
        // 非敏感的查询参数保留
        Assert.Contains("user=bob", output);
        Assert.Contains("password=<redacted>", output);
        Assert.Contains("token=<redacted>", output);
    }

    [Fact]
    public void Redact_RemovesJsonSecrets()
    {
        string input = "{\"user\":\"bob\",\"password\":\"s3cret!\",\"sessionId\": \"abcdef\"}";
        string output = CrashReporter.Redact(input);

        Assert.DoesNotContain("s3cret!", output);
        Assert.DoesNotContain("abcdef", output);
        Assert.Contains("\"user\":\"bob\"", output);
    }

    [Fact]
    public void Redact_LeavesOrdinaryTextAlone()
    {
        string input = "Roblox process started, pid 1234, version 3.5.0\nLoading FastFlags from C:\\Users\\bob\\AppData";

        Assert.Equal(input, CrashReporter.Redact(input));
    }

    [Fact]
    public void Redact_HandlesNullAndEmpty()
    {
        Assert.Equal("", CrashReporter.Redact(null));
        Assert.Equal("", CrashReporter.Redact(""));
    }

    // ── 捕获 ──────────────────────────────────────────────────────────

    [Fact]
    public void Capture_RecordsExceptionDetailsAndTrimsLogTail()
    {
        var log = new List<string>();
        for (int i = 0; i < 200; i++)
            log.Add($"log line {i}");

        Exception ex;
        try
        {
            throw new InvalidOperationException("outer failure", new ArgumentException("inner failure"));
        }
        catch (Exception caught)
        {
            ex = caught;
        }

        var when = new DateTime(2026, 12, 19, 12, 34, 56, DateTimeKind.Utc);
        CrashReport report = CrashReporter.Capture(ex, "UI thread", log, "3.6.0", "full", when);

        Assert.Equal(typeof(InvalidOperationException).FullName, report.ExceptionType);
        Assert.Equal("outer failure", report.Message);
        Assert.Contains("ArgumentException", report.InnerExceptions);
        Assert.Contains("inner failure", report.InnerExceptions);
        Assert.Equal("UI thread", report.Source);
        Assert.Equal("3.6.0", report.Version);
        Assert.Equal("full", report.Variant);
        Assert.Equal(when, report.TimestampUtc);
        Assert.Equal("crash-20261219-123456.txt", report.FileName);

        // 只留最后 LogTailLines 行
        string[] tailLines = report.LogTail.Split(Environment.NewLine);
        Assert.Equal(CrashReporter.LogTailLines, tailLines.Length);
        Assert.Contains("log line 199", report.LogTail);
        Assert.DoesNotContain("log line 0\n", report.LogTail);
        Assert.DoesNotContain("log line 1\r\n", report.LogTail);

        string text = report.ToText();
        Assert.Contains("Version: 3.6.0 (full)", text);
        Assert.Contains("InvalidOperationException", text);
        Assert.Contains("Stack trace:", text);
        Assert.Contains("Recent log:", text);
    }

    [Fact]
    public void Capture_RedactsSecretsInLogTailAndMessage()
    {
        var log = new[] { "Cookie: .ROBLOSECURITY=SUPERSECRET; ok", "normal line" };
        var ex = new Exception("failed with token=leakme");

        CrashReport report = CrashReporter.Capture(ex, "test", log, "3.6.0", "lite");

        Assert.DoesNotContain("SUPERSECRET", report.ToText());
        Assert.DoesNotContain("leakme", report.ToText());
        Assert.Contains("normal line", report.LogTail);
    }

    [Fact]
    public void Capture_TitleIsSingleLine()
    {
        var ex = new Exception("line one\nline two");
        CrashReport report = CrashReporter.Capture(ex, "test");

        Assert.DoesNotContain("\n", report.Title);
        Assert.StartsWith("[BUG]", report.Title);
    }

    // ── 写文件与清理 ──────────────────────────────────────────────────

    [Fact]
    public void Write_SavesReportAndHandlesNameCollision()
    {
        var when = new DateTime(2026, 12, 19, 1, 2, 3, DateTimeKind.Utc);
        CrashReport report = CrashReporter.Capture(new Exception("boom"), "test", null, "3.6.0", "full", when);

        string? first = CrashReporter.Write(report, _tempDir);
        string? second = CrashReporter.Write(report, _tempDir);

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.NotEqual(first, second);
        Assert.True(File.Exists(first));
        Assert.True(File.Exists(second));
        Assert.EndsWith("crash-20261219-010203.txt", first);
        Assert.EndsWith("crash-20261219-010203-2.txt", second);
        Assert.Contains("boom", File.ReadAllText(first!));
    }

    [Fact]
    public void CleanupOldReports_KeepsNewestReports()
    {
        for (int i = 0; i < 6; i++)
        {
            string path = Path.Combine(_tempDir, $"crash-2026121{i}-000000.txt");
            File.WriteAllText(path, "x");
            File.SetLastWriteTimeUtc(path, new DateTime(2026, 12, 1, 0, 0, i, DateTimeKind.Utc));
        }

        // 无关文件不能动
        string other = Path.Combine(_tempDir, "notes.txt");
        File.WriteAllText(other, "keep");

        CrashReporter.CleanupOldReports(_tempDir, keep: 2);

        string[] remaining = Directory.GetFiles(_tempDir, "crash-*.txt").Select(f => Path.GetFileName(f)!).OrderBy(x => x).ToArray();
        Assert.Equal(new[] { "crash-20261214-000000.txt", "crash-20261215-000000.txt" }, remaining);
        Assert.True(File.Exists(other));
    }

    [Fact]
    public void Write_ReturnsNullOnBadDirectory()
    {
        CrashReport report = CrashReporter.Capture(new Exception("boom"), "test");
        string fileAsDir = Path.Combine(_tempDir, "blocker");
        File.WriteAllText(fileAsDir, "not a directory");

        Assert.Null(CrashReporter.Write(report, fileAsDir));
    }

    // ── GitHub issue 链接 ─────────────────────────────────────────────

    [Fact]
    public void BuildIssueUrl_PrefillsTemplateFields()
    {
        string url = CrashReporter.BuildIssueUrl("hckerelauk-git/Luckstrap", "[BUG] boom", "report body", "3.6.0");

        Assert.StartsWith("https://github.com/hckerelauk-git/Luckstrap/issues/new?", url);
        Assert.Contains("template=bug_report.yaml", url);
        Assert.Contains("version=3.6.0", url);
        Assert.Contains("title=" + Uri.EscapeDataString("[BUG] boom"), url);
        Assert.EndsWith("&log=" + Uri.EscapeDataString("report body"), url);
    }

    [Fact]
    public void BuildIssueUrl_TruncatesLongReportsToFitLengthLimit()
    {
        var sb = new StringBuilder();
        for (int i = 0; i < 5000; i++)
            sb.Append("崩溃日志行 ").Append(i).Append('\n');

        string url = CrashReporter.BuildIssueUrl("hckerelauk-git/Luckstrap", "[BUG] big", sb.ToString(), "3.6.0", maxLength: 4000);

        Assert.True(url.Length <= 4000, $"url length {url.Length}");
        Assert.StartsWith("https://github.com/hckerelauk-git/Luckstrap/issues/new?template=bug_report.yaml", url);

        string encoded = url[(url.IndexOf("&log=", StringComparison.Ordinal) + 5)..];
        string decoded = Uri.UnescapeDataString(encoded);
        Assert.True(decoded.Length > 0);
        // 截断后仍应是原报告的前缀
        Assert.StartsWith(decoded, sb.ToString()[..decoded.Length]);
    }

    [Fact]
    public void BuildIssueUrl_DropsLogWhenNoRoom()
    {
        string url = CrashReporter.BuildIssueUrl("hckerelauk-git/Luckstrap", "[BUG] x", "body", "3.6.0", maxLength: 20);

        Assert.DoesNotContain("log=", url);
        Assert.StartsWith("https://github.com/hckerelauk-git/Luckstrap/issues/new?", url);
    }

    [Fact]
    public void BuildIssueUrl_HandlesNullReport()
    {
        string url = CrashReporter.BuildIssueUrl("hckerelauk-git/Luckstrap", "t", null);

        Assert.Contains("&log=", url);
        Assert.DoesNotContain("version=", url);
    }
}
