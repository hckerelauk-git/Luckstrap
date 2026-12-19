using System.IO;
using System.Security.Cryptography;
using System.Text;

using Bloxstrap.Integrations;

using Xunit;

namespace Bloxstrap.Tests;

public class UpdateServiceTests : IDisposable
{
    private readonly string _tempDir;

    public UpdateServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "luckstrap-tests-" + Guid.NewGuid().ToString("N"));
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

    // ── tag 解析 ──────────────────────────────────────────────────────

    [Theory]
    [InlineData("<a href=\"/hckerelauk-git/Luckstrap/releases/tag/v3.5.0\">Latest</a>", "v3.5.0")]
    [InlineData("<a href=\"/hckerelauk-git/Luckstrap/releases/tag/3.6.0\">x</a>", "3.6.0")]
    [InlineData("<link href=\"/releases/tag/v3.5.0\">", "v3.5.0")]
    [InlineData("no release here", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ExtractLatestReleaseTag_ParsesHtml(string? html, string? expected)
    {
        Assert.Equal(expected, UpdateService.ExtractLatestReleaseTag(html));
    }

    // ── 产物名与下载地址 ──────────────────────────────────────────────

    [Theory]
    [InlineData("full", "Luckstrap-full.exe")]
    [InlineData("lite", "Luckstrap-lite.exe")]
    [InlineData("lite-folder", "Luckstrap-lite.exe")]
    [InlineData("full-compressed", "Luckstrap.exe")]
    [InlineData("", "Luckstrap.exe")]
    [InlineData("unknown", "Luckstrap.exe")]
    public void GetAssetName_MapsVariantToReleaseAsset(string variant, string expected)
    {
        Assert.Equal(expected, UpdateService.GetAssetName(variant));
    }

    [Fact]
    public void BuildDownloadUrl_PointsAtReleaseAsset()
    {
        Assert.Equal(
            "https://github.com/hckerelauk-git/Luckstrap/releases/download/v3.5.0/Luckstrap-full.exe",
            UpdateService.BuildDownloadUrl("hckerelauk-git/Luckstrap", "v3.5.0", "Luckstrap-full.exe"));
    }

    [Fact]
    public void BuildDownloadUrls_TriesMirrorsFirstThenDirect()
    {
        string direct = "https://github.com/o/r/releases/download/v1/Luckstrap.exe";
        var urls = UpdateService.BuildDownloadUrls(new[] { "https://mirror-a/", "", "https://mirror-b/" }, direct);

        Assert.Equal(new[]
        {
            "https://mirror-a/" + direct,
            "https://mirror-b/" + direct,
            direct
        }, urls);
    }

    [Fact]
    public void GetSourceName_ReturnsDirectOrMirrorHost()
    {
        string direct = "https://github.com/o/r/releases/download/v1/Luckstrap.exe";

        Assert.Equal("direct", UpdateService.GetSourceName(direct, direct));
        Assert.Equal("mirror-a", UpdateService.GetSourceName("https://mirror-a/" + direct, direct));
    }

    // ── 校验和 ────────────────────────────────────────────────────────

    private const string HashA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string HashB = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    [Fact]
    public void ParseChecksums_HandlesCommonFormats()
    {
        string text =
            "# comment line\r\n" +
            "\r\n" +
            HashA + "  Luckstrap-full.exe\r\n" +
            HashB.ToUpperInvariant() + " *Luckstrap.exe\n" +
            "not-a-hash  Luckstrap-lite.exe\n" +
            HashA + "\n" +
            "  " + HashA + "   dist/Luckstrap-lite.exe  \n" +
            "garbage line without hash";

        var sums = UpdateService.ParseChecksums(text);

        Assert.Equal(3, sums.Count);
        Assert.Equal(HashA, sums["Luckstrap-full.exe"]);
        Assert.Equal(HashB, sums["Luckstrap.exe"]);
        // 带路径的只按文件名收
        Assert.Equal(HashA, sums["Luckstrap-lite.exe"]);
        Assert.False(sums.ContainsKey("not-a-hash"));
    }

    [Fact]
    public void ParseChecksums_NullOrEmptyIsEmpty()
    {
        Assert.Empty(UpdateService.ParseChecksums(null));
        Assert.Empty(UpdateService.ParseChecksums(""));
    }

    [Fact]
    public void FindChecksum_IsCaseInsensitiveAndSafe()
    {
        var sums = UpdateService.ParseChecksums(HashA + "  Luckstrap.exe");

        Assert.Equal(HashA, UpdateService.FindChecksum(sums, "luckstrap.exe"));
        Assert.Null(UpdateService.FindChecksum(sums, "missing.exe"));
        Assert.Null(UpdateService.FindChecksum(null, "Luckstrap.exe"));
        Assert.Null(UpdateService.FindChecksum(sums, ""));
    }

    [Fact]
    public void ComputeSha256_MatchesKnownHash()
    {
        string path = Path.Combine(_tempDir, "sample.bin");
        // 注意别用 File.WriteAllText(..., Encoding.UTF8)：那个会写 BOM，哈希对不上
        byte[] content = Encoding.UTF8.GetBytes("luckstrap");
        File.WriteAllBytes(path, content);

        string expected = Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();

        Assert.Equal(expected, UpdateService.ComputeSha256(path));
    }

    [Fact]
    public void VerifyChecksum_DetectsMatchAndMismatch()
    {
        string path = Path.Combine(_tempDir, "sample.bin");
        File.WriteAllText(path, "luckstrap");
        string hash = UpdateService.ComputeSha256(path);

        Assert.True(UpdateService.VerifyChecksum(path, hash));
        Assert.True(UpdateService.VerifyChecksum(path, hash.ToUpperInvariant()));
        Assert.True(UpdateService.VerifyChecksum(path, "  " + hash + "  "));
        Assert.False(UpdateService.VerifyChecksum(path, HashA));
        Assert.False(UpdateService.VerifyChecksum(path, null));
        Assert.False(UpdateService.VerifyChecksum(path, ""));
        Assert.False(UpdateService.VerifyChecksum(Path.Combine(_tempDir, "missing.bin"), hash));
    }

    // ── 已下载文件的可用性 ────────────────────────────────────────────

    [Fact]
    public void IsUsableUpdateFile_RejectsMissingAndTinyFiles()
    {
        string missing = Path.Combine(_tempDir, "missing.exe");
        string tiny = Path.Combine(_tempDir, "tiny.exe");
        File.WriteAllText(tiny, "error page");

        Assert.False(UpdateService.IsUsableUpdateFile(missing));
        Assert.False(UpdateService.IsUsableUpdateFile(tiny));
    }

    [Fact]
    public void IsUsableUpdateFile_ChecksSizeAndOptionalHash()
    {
        string path = Path.Combine(_tempDir, "big.exe");
        using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            fs.SetLength(UpdateService.MinimumUpdateSize + 1);

        Assert.True(UpdateService.IsUsableUpdateFile(path));
        Assert.True(UpdateService.IsUsableUpdateFile(path, UpdateService.ComputeSha256(path)));
        Assert.False(UpdateService.IsUsableUpdateFile(path, HashA));
    }

    // ── 临时目录清理 ──────────────────────────────────────────────────

    [Fact]
    public void CleanupStaleDownloads_RemovesOldPackagesAndPartFilesOnly()
    {
        string keep = Path.Combine(_tempDir, "Luckstrap-v3.6.0.exe");
        string old = Path.Combine(_tempDir, "Luckstrap-v3.5.0.exe");
        string part = Path.Combine(_tempDir, "Luckstrap-v3.6.0.exe.part");
        string unrelated = Path.Combine(_tempDir, "notes.txt");

        File.WriteAllText(keep, "keep");
        File.WriteAllText(old, "old");
        File.WriteAllText(part, "part");
        File.WriteAllText(unrelated, "notes");

        int removed = UpdateService.CleanupStaleDownloads(_tempDir, Path.GetFileName(keep));

        Assert.Equal(2, removed);
        Assert.True(File.Exists(keep));
        Assert.False(File.Exists(old));
        Assert.False(File.Exists(part));
        Assert.True(File.Exists(unrelated));
    }

    [Fact]
    public void CleanupStaleDownloads_MissingDirectoryIsNoOp()
    {
        Assert.Equal(0, UpdateService.CleanupStaleDownloads(Path.Combine(_tempDir, "nope"), "x"));
    }
}
