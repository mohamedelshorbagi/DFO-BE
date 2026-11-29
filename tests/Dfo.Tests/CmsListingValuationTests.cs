using Dfo.Application;
using Dfo.Domain;
using Xunit;

public class CmsListingValuationTests
{
    [Theory]
    [InlineData("About DFO — Egypt!", "about-dfo-egypt")]
    [InlineData("  /privacy_and terms/ ", "privacy-and-terms")]
    [InlineData("عن المنصة", "")]
    [InlineData(null, "")]
    public void Slug_keeps_only_latin_letters_digits_and_hyphens(string? raw, string expected) =>
        Assert.Equal(expected, CmsRules.Slug(raw));

    [Fact]
    public void Slug_is_capped_at_100_characters() => Assert.Equal(100, CmsRules.Slug(new string('a', 300)).Length);

    [Fact]
    public void Amenities_are_trimmed_deduplicated_and_capped()
    {
        var raw = new List<string?> { " Pool ", "pool", "", null, new string('x', 200) };
        raw.AddRange(Enumerable.Range(0, 50).Select(i => (string?)$"item {i}"));

        var clean = ListingDetails.CleanAmenities(raw);

        Assert.Equal(ListingDetails.MaxAmenities, clean.Count);
        Assert.Equal("Pool", clean[0]);
        Assert.Equal(80, clean[1].Length);
    }

    [Fact]
    public void Vicinity_drops_unnamed_rows_and_blank_optional_values()
    {
        var clean = ListingDetails.CleanVicinity(
        [
            new VicinityItem("  AUC Campus ", " ", "8 min", null, "📍"),
            new VicinityItem("   ", Time: "3 min"),
            null,
            new VicinityItem("auc campus", Time: "9 min")
        ]);

        var only = Assert.Single(clean);
        Assert.Equal(new VicinityItem("AUC Campus", null, "8 min", null, "📍"), only);
    }

    [Fact]
    public void Vicinity_is_capped()
    {
        var raw = Enumerable.Range(0, 60).Select(i => new VicinityItem($"place {i}"));
        Assert.Equal(ListingDetails.MaxVicinityItems, ListingDetails.CleanVicinity(raw).Count);
    }

    [Fact]
    public void No_listings_means_no_estimate()
    {
        var v = ValuationRules.Estimate([], "Mivida", "villa", 200);

        Assert.Equal(0, v.SampleSize);
        Assert.Equal("none", v.Basis);
        Assert.Null(v.Value);
        Assert.Null(v.MonthlyRent);
    }

    [Fact]
    public void Estimate_prefers_the_same_compound_and_type_and_uses_the_median()
    {
        Comparable[] city =
        [
            new("Mivida", "villa", false, 10_000_000, 100),     // 100k / m2
            new("Mivida", "villa", false, 12_000_000, 100),     // 120k
            new("Mivida", "villa", false, 20_000_000, 100),     // 200k
            new("Mivida", "apartment", false, 1_000_000, 100),
            new("Other", "villa", false, 1_000_000, 100),
            new("Mivida", "villa", true, 60_000, 100)           // rent: 600 / m2 per month
        ];

        var v = ValuationRules.Estimate(city, "mivida", "VILLA", 200);

        Assert.Equal("compound_type", v.Basis);
        Assert.Equal(3, v.SampleSize);
        Assert.Equal(120_000, v.PricePerSqm);
        Assert.Equal(24_000_000, v.Value);
        Assert.Equal(22_000_000, v.Low);
        Assert.Equal(32_000_000, v.High);
        Assert.Equal(120_000, v.MonthlyRent);
        Assert.Equal(6.0m, v.RentalYieldPercent);
    }

    [Fact]
    public void Estimate_widens_to_the_city_when_nothing_matches()
    {
        var v = ValuationRules.Estimate([new("Other", "office", false, 5_000_000, 100)], "Mivida", "villa", 100);

        Assert.Equal("city", v.Basis);
        Assert.Equal(5_000_000, v.Value);
        Assert.Null(v.RentalYieldPercent);
    }
}
