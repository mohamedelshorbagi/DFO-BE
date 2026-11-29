using Dfo.Domain;

namespace Dfo.Application;

/// <summary>Cleans the free-text lists an owner types into the listing wizard: capped so they can't bloat rows.</summary>
public static class ListingDetails
{
    public const int MaxAmenities = 30;
    public const int MaxVicinityItems = 20;

    public static List<string> CleanAmenities(IEnumerable<string?>? raw) =>
        (raw ?? []).Select(a => Clip(a, 80)).Where(a => a.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxAmenities).ToList();

    public static List<VicinityItem> CleanVicinity(IEnumerable<VicinityItem?>? raw) =>
        (raw ?? [])
            .Where(v => v is not null && Clip(v.Name, 120).Length > 0)
            .Select(v => new VicinityItem(Clip(v!.Name, 120), Optional(v.NameAr, 120), Optional(v.Time, 40),
                                          Optional(v.TimeAr, 40), Optional(v.Icon, 8)))
            .DistinctBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
            .Take(MaxVicinityItems).ToList();

    private static string Clip(string? s, int max)
    {
        var t = (s ?? "").Trim();
        if (t.Length <= max) return t;
        // Never cut an emoji or other surrogate pair in half.
        return t[..(char.IsHighSurrogate(t[max - 1]) ? max - 1 : max)];
    }

    private static string? Optional(string? s, int max) => Clip(s, max) is { Length: > 0 } t ? t : null;
}
