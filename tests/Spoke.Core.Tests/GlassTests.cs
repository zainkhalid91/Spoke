using Spoke.Core;
using Xunit;

namespace Spoke.Core.Tests;

public class GlassTests
{
    [Theory]
    [InlineData("{}", true)]
    [InlineData("""{ "glass": true }""", true)]
    [InlineData("""{ "glass": false }""", false)]
    public void Glass_parses_and_defaults_on(string json, bool expected)
    {
        var r = ConfigLoader.Parse(json);
        Assert.Empty(r.Errors);
        Assert.Equal(expected, r.Appearance.Glass);
    }

    [Fact]
    public void Default_appearance_is_glass() => Assert.True(Appearance.Default.Glass);
}
