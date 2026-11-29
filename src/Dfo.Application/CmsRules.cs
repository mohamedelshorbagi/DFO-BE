using System.Text.RegularExpressions;

namespace Dfo.Application;

/// <summary>Allowed values and normalization for admin-managed site content.</summary>
public static partial class CmsRules
{
    public static readonly string[] CtaActions = ["none", "explore", "projects", "struggling_to_repay", "sell", "valuation", "page"];
    public static readonly string[] Themes = ["slate", "red", "emerald", "amber"];
    public static readonly string[] Placements = ["top_announcement", "homepage_promo"];

    /// <summary>Lower-case letters, digits and single hyphens, at most 100 characters. Empty when nothing usable is left.</summary>
    public static string Slug(string? raw)
    {
        var s = NonSlug().Replace((raw ?? "").Trim().ToLowerInvariant(), "-").Trim('-');
        return s.Length > 100 ? s[..100].TrimEnd('-') : s;
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonSlug();
}
