namespace Dfo.Application;

/// <summary>One live listing used as a price comparable.</summary>
public record Comparable(string? Compound, string Type, bool IsRent, decimal Price, double Area);

public record Valuation(
    int SampleSize, string Basis, decimal? PricePerSqm, decimal? Value, decimal? Low, decimal? High,
    int RentSampleSize, decimal? MonthlyRent, decimal? RentalYieldPercent);

/// <summary>Price estimates computed only from real listings; with no comparables there is no estimate.</summary>
public static class ValuationRules
{
    /// <summary>
    /// Uses the narrowest group of listings (all from one city) that has any data:
    /// same compound and type, then same compound, then same type, then the whole city.
    /// </summary>
    public static Valuation Estimate(IReadOnlyCollection<Comparable> city, string? compound, string? type, double area)
    {
        var usable = city.Where(c => c.Price > 0 && c.Area > 0).ToList();
        var (sales, basis) = Narrow(usable.Where(c => !c.IsRent).ToList(), compound, type);
        var (rents, _) = Narrow(usable.Where(c => c.IsRent).ToList(), compound, type);

        decimal? perSqm = null, value = null, low = null, high = null, rent = null, yield = null;
        if (sales.Count > 0)
        {
            var rates = sales.Select(PerSqm).OrderBy(r => r).ToList();
            var mid = Percentile(rates, 0.5m);
            perSqm = Math.Round(mid, 0);
            value = Math.Round(mid * (decimal)area, 0);
            low = Math.Round(Percentile(rates, 0.25m) * (decimal)area, 0);
            high = Math.Round(Percentile(rates, 0.75m) * (decimal)area, 0);
        }
        if (rents.Count > 0)
        {
            rent = Math.Round(Percentile(rents.Select(PerSqm).OrderBy(r => r).ToList(), 0.5m) * (decimal)area, 0);
            if (value is > 0) yield = Math.Round(rent.Value * 12 / value.Value * 100, 1);
        }
        return new Valuation(sales.Count, basis, perSqm, value, low, high, rents.Count, rent, yield);
    }

    private static decimal PerSqm(Comparable c) => c.Price / (decimal)c.Area;

    private static (List<Comparable>, string) Narrow(List<Comparable> all, string? compound, string? type)
    {
        bool InCompound(Comparable c) => !string.IsNullOrWhiteSpace(compound) && string.Equals(c.Compound, compound, StringComparison.OrdinalIgnoreCase);
        bool OfType(Comparable c) => !string.IsNullOrWhiteSpace(type) && string.Equals(c.Type, type, StringComparison.OrdinalIgnoreCase);

        (Func<Comparable, bool>, string)[] steps =
        [
            (c => InCompound(c) && OfType(c), "compound_type"),
            (InCompound, "compound"),
            (OfType, "city_type")
        ];
        foreach (var (match, name) in steps)
        {
            var hit = all.Where(match).ToList();
            if (hit.Count > 0) return (hit, name);
        }
        return (all, all.Count > 0 ? "city" : "none");
    }

    /// <summary>Linear interpolation between the closest ranks of an already sorted, non-empty list.</summary>
    private static decimal Percentile(List<decimal> sorted, decimal p)
    {
        var rank = p * (sorted.Count - 1);
        var i = (int)Math.Floor(rank);
        var next = Math.Min(i + 1, sorted.Count - 1);
        return sorted[i] + (sorted[next] - sorted[i]) * (rank - i);
    }
}
