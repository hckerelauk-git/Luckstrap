using Bloxstrap.Enums;

using Xunit;

namespace Bloxstrap.Tests;

public class VersionTests
{
    [Theory]
    [InlineData("3.5.0", "3.5.0.0")]
    [InlineData("v3.5.0", "3.5.0.0")]
    [InlineData("V3.5.0", "3.5.0.0")]
    [InlineData("3.5.0+abc1234", "3.5.0.0")]
    [InlineData("v3.5.0+abc1234", "3.5.0.0")]
    [InlineData("3.5", "3.5.0.0")]
    [InlineData("3.5.0.1", "3.5.0.1")]
    [InlineData("v3.6.0-beta.1", "3.6.0.0")]
    public void GetVersionFromString_AlwaysReturnsFourPartVersion(string input, string expected)
    {
        Assert.Equal(Version.Parse(expected), Utilities.GetVersionFromString(input));
    }

    [Fact]
    public void GetVersionFromString_ThrowsOnGarbage()
    {
        Assert.ThrowsAny<Exception>(() => Utilities.GetVersionFromString("not-a-version"));
    }

    [Theory]
    [InlineData("3.5.0", "3.5.0.0", VersionComparison.Equal)]
    [InlineData("3.5.0.0", "3.5.0", VersionComparison.Equal)]
    [InlineData("3.5", "3.5.0.0", VersionComparison.Equal)]
    [InlineData("3.4.3", "v3.5.0", VersionComparison.LessThan)]
    [InlineData("v3.5.0", "3.4.3", VersionComparison.GreaterThan)]
    [InlineData("3.10.0", "3.9.9", VersionComparison.GreaterThan)]
    [InlineData("3.5.0", "3.5.1", VersionComparison.LessThan)]
    [InlineData("3.6.0", "3.6.0.0", VersionComparison.Equal)]
    public void CompareVersions_TreatsMissingPartsAsZero(string left, string right, VersionComparison expected)
    {
        Assert.Equal(expected, Utilities.CompareVersions(left, right));
    }

    [Theory]
    [InlineData("https://github.com/hckerelauk-git/Luckstrap/releases/tag/v3.5.0", "v3.5.0")]
    [InlineData("https://ghproxy.net/https://github.com/hckerelauk-git/Luckstrap/releases/tag/v3.6.1", "v3.6.1")]
    [InlineData("https://github.com/hckerelauk-git/Luckstrap/releases/tag/3.6.0", "3.6.0")]
    [InlineData("https://github.com/hckerelauk-git/Luckstrap/releases/tag/v3.6.0-beta.1", "v3.6.0-beta.1")]
    public void ExtractTagFromUri_WorksForDirectAndMirrorUrls(string url, string expected)
    {
        Assert.Equal(expected, Integrations.UpdateService.ExtractTagFromUri(new Uri(url)));
    }

    [Fact]
    public void ExtractTagFromUri_ReturnsNullWhenNoTag()
    {
        Assert.Null(Integrations.UpdateService.ExtractTagFromUri(null));
        Assert.Null(Integrations.UpdateService.ExtractTagFromUri(new Uri("https://github.com/hckerelauk-git/Luckstrap/releases")));
    }
}
