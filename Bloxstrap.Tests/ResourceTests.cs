using System.Collections;
using System.Globalization;
using System.Resources;

using Bloxstrap.Resources;

using Xunit;

namespace Bloxstrap.Tests;

/// <summary>
/// 资源文件完整性：每个语言包不能有空的翻译、不能有中立资源里不存在的键；
/// 简体中文和英文必须完全对齐，新增字符串不能只加一边
/// </summary>
public class ResourceTests
{
    private static Dictionary<string, string> LoadSatellite(CultureInfo culture)
    {
        ResourceSet? set;

        try
        {
            set = Strings.ResourceManager.GetResourceSet(culture, createIfNotExists: true, tryParents: false);
        }
        catch (MissingManifestResourceException)
        {
            return new Dictionary<string, string>();
        }
        catch (MissingSatelliteAssemblyException)
        {
            return new Dictionary<string, string>();
        }

        if (set is null)
            return new Dictionary<string, string>();

        var result = new Dictionary<string, string>();

        foreach (DictionaryEntry entry in set)
        {
            if (entry.Key is string key)
                result[key] = entry.Value as string ?? "";
        }

        return result;
    }

    [Fact]
    public void Neutral_HasKeysAndNoEmptyValues()
    {
        var neutral = LoadSatellite(CultureInfo.InvariantCulture);

        Assert.True(neutral.Count > 800, $"only {neutral.Count} neutral strings");
        Assert.All(neutral, pair => Assert.False(String.IsNullOrWhiteSpace(pair.Value), $"empty value for {pair.Key}"));
    }

    [Fact]
    public void SimplifiedChinese_HasExactlyTheSameKeysAsNeutral()
    {
        var neutral = LoadSatellite(CultureInfo.InvariantCulture);
        var chinese = LoadSatellite(new CultureInfo("zh-CN"));

        Assert.NotEmpty(chinese);

        string[] missing = neutral.Keys.Except(chinese.Keys).OrderBy(x => x).ToArray();
        string[] extra = chinese.Keys.Except(neutral.Keys).OrderBy(x => x).ToArray();

        Assert.True(missing.Length == 0, "zh-CN is missing: " + String.Join(", ", missing.Take(20)));
        Assert.True(extra.Length == 0, "zh-CN has unknown keys: " + String.Join(", ", extra.Take(20)));
        Assert.All(chinese, pair => Assert.False(String.IsNullOrWhiteSpace(pair.Value), $"empty zh-CN value for {pair.Key}"));
    }

    [Theory]
    [InlineData("Menu.Bloxstrap.Updates.Section")]
    [InlineData("Menu.Bloxstrap.CheckNow.Button")]
    [InlineData("Menu.Bloxstrap.CrashReports.Title")]
    [InlineData("Dialog.Exception.CopyReport")]
    [InlineData("Dialog.Exception.ReportSaved")]
    [InlineData("Menu.Search.Placeholder")]
    [InlineData("Menu.UnsavedIndicator")]
    public void NewKeys_ExistInNeutralAndChinese(string key)
    {
        var neutral = LoadSatellite(CultureInfo.InvariantCulture);
        var chinese = LoadSatellite(new CultureInfo("zh-CN"));

        Assert.True(neutral.ContainsKey(key), "missing neutral key " + key);
        Assert.True(chinese.ContainsKey(key), "missing zh-CN key " + key);
    }

    [Fact]
    public void EveryInstalledLocale_OnlyOverridesKnownKeysWithNonEmptyValues()
    {
        var neutral = LoadSatellite(CultureInfo.InvariantCulture);

        foreach (string identifier in Locale.SupportedLocales.Keys)
        {
            if (identifier is "nil" or "en")
                continue;

            var culture = new CultureInfo(identifier);
            var values = LoadSatellite(culture);

            // 没有资源文件的语言（靠回退到英文）跳过
            if (values.Count == 0)
                continue;

            string[] unknown = values.Keys.Except(neutral.Keys).ToArray();
            Assert.True(unknown.Length == 0, $"{identifier} has unknown keys: {String.Join(", ", unknown.Take(10))}");

            foreach (var pair in values)
                Assert.False(String.IsNullOrWhiteSpace(pair.Value), $"{identifier}: empty value for {pair.Key}");
        }
    }

    [Fact]
    public void SimplifiedChinese_TranslatesTheNewStrings()
    {
        var chinese = LoadSatellite(new CultureInfo("zh-CN"));

        Assert.Equal("更新", chinese["Menu.Bloxstrap.Updates.Section"]);
        Assert.Equal("搜索设置", chinese["Menu.Search.Placeholder"]);
        Assert.Equal("复制报告", chinese["Dialog.Exception.CopyReport"]);
    }
}
