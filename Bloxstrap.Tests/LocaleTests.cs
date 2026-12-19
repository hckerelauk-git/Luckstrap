using System.Globalization;

using Bloxstrap.Resources;

using Xunit;

namespace Bloxstrap.Tests;

public class LocaleTests : IDisposable
{
    private readonly CultureInfo _originalUiCulture;
    private readonly CultureInfo _originalDefaultUiCulture;

    public LocaleTests()
    {
        _originalUiCulture = CultureInfo.CurrentUICulture;
        _originalDefaultUiCulture = CultureInfo.DefaultThreadCurrentUICulture ?? CultureInfo.CurrentUICulture;
    }

    public void Dispose()
    {
        CultureInfo.DefaultThreadCurrentUICulture = _originalDefaultUiCulture;
        Thread.CurrentThread.CurrentUICulture = _originalUiCulture;
    }

    [Fact]
    public void SupportedLocales_ContainCoreEntries()
    {
        Assert.True(Locale.SupportedLocales.ContainsKey("nil"));
        Assert.True(Locale.SupportedLocales.ContainsKey("en"));
        Assert.True(Locale.SupportedLocales.ContainsKey("zh-CN"));
        Assert.All(Locale.SupportedLocales, pair => Assert.False(String.IsNullOrWhiteSpace(pair.Value)));
    }

    [Fact]
    public void GetIdentifierFromName_RoundTrips()
    {
        Assert.Equal("zh-CN", Locale.GetIdentifierFromName(Locale.SupportedLocales["zh-CN"]));
        Assert.Equal("de", Locale.GetIdentifierFromName("Deutsch"));
        Assert.Equal("nil", Locale.GetIdentifierFromName("not a language"));
    }

    [Fact]
    public void GetLanguages_StartsWithSystemDefaultAndHasNoDuplicates()
    {
        var languages = Locale.GetLanguages();

        Assert.Equal(Strings.Common_SystemDefault, languages[0]);
        Assert.Equal(languages.Count, languages.Distinct().Count());
        Assert.Contains("English", languages);
        Assert.Contains("中文 (简体)", languages);
    }

    [Fact]
    public void Set_ExplicitLocaleChangesUiCultureAndRightToLeft()
    {
        Locale.Set("zh-CN");

        Assert.Equal("zh-CN", Locale.CurrentCulture.Name);
        Assert.Equal("zh-CN", CultureInfo.CurrentUICulture.Name);
        Assert.False(Locale.RightToLeft);

        Locale.Set("ar");

        Assert.Equal("ar", Locale.CurrentCulture.Name);
        Assert.True(Locale.RightToLeft);

        Locale.Set("nil");
    }

    [Fact]
    public void Set_BackToSystemDefaultRestoresOriginalCulture()
    {
        // 这就是之前「选了别的语言再切回跟随系统没反应」的 bug：
        // Set("nil") 读的是被改过的 Thread.CurrentUICulture，读回来还是上一个显式语言
        Locale.Initialize();

        string systemName = Locale.CurrentCulture.Name;

        Locale.Set("de");
        Assert.Equal("de", Locale.CurrentCulture.Name);

        Locale.Set("nil");

        Assert.Equal(systemName, Locale.CurrentCulture.Name);
        Assert.Equal(systemName, CultureInfo.CurrentUICulture.Name);
        Assert.Equal(systemName, Thread.CurrentThread.CurrentUICulture.Name);
        Assert.False(Locale.RightToLeft);
    }

    [Fact]
    public void Set_UnknownLocaleFallsBackToSystemDefault()
    {
        Locale.Initialize();
        string systemName = Locale.CurrentCulture.Name;

        Locale.Set("does-not-exist");

        Assert.Equal(systemName, Locale.CurrentCulture.Name);
    }

    [Fact]
    public void Set_SystemDefaultKeepsRealSystemCultureNotLastExplicitOne()
    {
        Locale.Initialize();
        string systemName = Locale.CurrentCulture.Name;

        Locale.Set("ja");
        Locale.Set("nil");
        Locale.Set("fr");
        Locale.Set("nil");

        Assert.Equal(systemName, Locale.CurrentCulture.Name);
        Assert.Equal(systemName, CultureInfo.CurrentUICulture.Name);
    }
}
