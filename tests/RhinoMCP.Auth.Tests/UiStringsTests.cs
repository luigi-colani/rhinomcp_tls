using System.Globalization;
using Xunit;
using RhinoMCPPlugin;

public class UiStringsTests
{
    [Fact]
    public void German_culture_selects_German()
    {
        Assert.Equal("Token generieren", UiStrings.ForCulture(CultureInfo.GetCultureInfo("de-DE")).GenerateToken);
    }

    [Fact]
    public void Simplified_Chinese_selects_Chinese()
    {
        Assert.Equal("生成令牌", UiStrings.ForCulture(CultureInfo.GetCultureInfo("zh-CN")).GenerateToken);
    }

    [Fact]
    public void Japanese_selects_Japanese()
    {
        Assert.Equal("トークンを生成", UiStrings.ForCulture(CultureInfo.GetCultureInfo("ja-JP")).GenerateToken);
    }

    [Fact]
    public void Unknown_culture_falls_back_to_English()
    {
        Assert.Equal("Generate token", UiStrings.ForCulture(CultureInfo.GetCultureInfo("ru-RU")).GenerateToken);
    }

    [Fact]
    public void Null_culture_falls_back_to_English()
    {
        Assert.Equal("Generate token", UiStrings.ForCulture(null).GenerateToken);
    }
}
