using Dfo.Application;
using Xunit;

namespace Dfo.Tests;

public class ProjectRulesTests
{
    [Theory]
    [InlineData("Palm Hills New Cairo", "palm-hills-new-cairo")]
    [InlineData("  Allegria -- SODIC!! ", "allegria-sodic")]
    [InlineData("بالم هيلز", "project")]
    [InlineData("", "project")]
    public void Slugify(string input, string expected) => Assert.Equal(expected, ProjectRules.Slugify(input));

    [Fact]
    public void UniqueSlug_appends_counter()
    {
        var taken = new HashSet<string> { "a", "a-2" };
        Assert.Equal("a-3", ProjectRules.UniqueSlug("a", taken.Contains));
        Assert.Equal("b", ProjectRules.UniqueSlug("b", taken.Contains));
    }

    [Fact]
    public void ValidatePdf_cases()
    {
        var pdf = new byte[] { 0x25, 0x50, 0x44, 0x46 };
        Assert.Null(ProjectRules.ValidatePdf("application/pdf", 100, pdf));
        Assert.NotNull(ProjectRules.ValidatePdf("image/png", 100, pdf));
        Assert.NotNull(ProjectRules.ValidatePdf("application/pdf", 100, new byte[] { 1, 2, 3, 4 }));
        Assert.NotNull(ProjectRules.ValidatePdf("application/pdf", 0, pdf));
        Assert.NotNull(ProjectRules.ValidatePdf("application/pdf", ProjectRules.MaxMasterPlanBytes + 1, pdf));
    }

    [Fact]
    public void Contact_validation()
    {
        Assert.True(ProjectRules.IsValidEmail("a@b.co"));
        Assert.False(ProjectRules.IsValidEmail("nope"));
        Assert.True(ProjectRules.IsValidPhone("+20 100 123 4567"));
        Assert.False(ProjectRules.IsValidPhone("abc"));
    }
}
