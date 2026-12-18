using SpeedrunGym.Source.Menu;
using Xunit;

namespace SpeedrunGym.Tests;

public sealed class TechniqueFilterTests {
    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 1)]
    public void CountsReflectTheQueryAcrossBothViews(bool enabledOnly, int visible) {
        var filter = new TechniqueFilter("pogo", enabledOnly);
        Assert.True(filter.Include("Neutral Pogos", "", "Pogos", "", true));
        Assert.Equal(!enabledOnly, filter.Include("Down Dash Glide", "", "Pogos", "", false));
        Assert.False(filter.Include("Dash vault", "", "Dashes", "", true));
        Assert.Equal(2, filter.All);
        Assert.Equal(1, filter.Enabled);
        Assert.Equal(visible, filter.Visible);
    }

    [Theory]
    [InlineData("NEEDLE dash-reset", true)]
    [InlineData("nail / jump", true)]
    [InlineData("  \t ", true)]
    [InlineData("jump pogo", false)]
    public void TermsCanMatchTheGuideNameAliasGroupAndDescription(string query, bool matches) {
        var filter = new TechniqueFilter(query, false);
        Assert.Equal(matches, filter.Include("Nail dash resets", "Needle dash reset", "Needle", "Low jump", false));
    }

    [Fact]
    public void NoEnabledMatchesIsDifferentFromAnEmptySearchResult() {
        var filter = new TechniqueFilter("glide", true);
        Assert.False(filter.Include("Down Dash Glide", "", "Pogos", "", false));
        Assert.Equal(1, filter.All);
        Assert.Equal(0, filter.Visible);
        Assert.Equal(0, filter.Enabled);
    }
}
