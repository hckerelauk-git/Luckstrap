using Xunit;

namespace Bloxstrap.Tests;

public class UtilitiesTests
{
    [Theory]
    [InlineData("1818", "1818")]
    [InlineData("  1818  ", "1818")]
    [InlineData("https://www.roblox.com/games/1818/Classic-Crossroads", "1818")]
    [InlineData("https://www.roblox.com/games/1818?privateServerLinkCode=abc", "1818")]
    [InlineData("https://www.roblox.com/games/920587237/Adopt-Me", "920587237")]
    [InlineData("roblox://experiences/start?placeId=1818", "1818")]
    [InlineData("not a place", "")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData(null, "")]
    public void ExtractPlaceId_ParsesSupportedInputs(string? input, string expected)
    {
        Assert.Equal(expected, Utilities.ExtractPlaceId(input));
    }
}
