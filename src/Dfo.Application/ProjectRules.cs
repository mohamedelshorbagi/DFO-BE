using System.Text;
using System.Text.RegularExpressions;

namespace Dfo.Application;

/// <summary>Pure helpers for the real-estate projects feature.</summary>
public static class ProjectRules
{
    public const long MaxMasterPlanBytes = 15 * 1024 * 1024;
    public static readonly string[] ContactMethods = ["phone", "email", "whatsapp"];

    /// <summary>Lower-case ASCII slug. Names with no ASCII letters/digits (e.g. Arabic only) fall back to "project".</summary>
    public static string Slugify(string? name)
    {
        var sb = new StringBuilder();
        var lastDash = true;
        foreach (var ch in (name ?? "").Trim().ToLowerInvariant())
        {
            if (ch is >= 'a' and <= 'z' or >= '0' and <= '9') { sb.Append(ch); lastDash = false; }
            else if (!lastDash) { sb.Append('-'); lastDash = true; }
        }
        var s = sb.ToString().Trim('-');
        if (s.Length > 80) s = s[..80].Trim('-');
        return s.Length == 0 ? "project" : s;
    }

    /// <summary>Returns the slug, or slug-2, slug-3 ... for the first candidate not already taken.</summary>
    public static string UniqueSlug(string baseSlug, Func<string, bool> taken)
    {
        if (!taken(baseSlug)) return baseSlug;
        for (var i = 2; ; i++)
        {
            var c = $"{baseSlug}-{i}";
            if (!taken(c)) return c;
        }
    }

    /// <summary>Null when valid, otherwise the error message.</summary>
    public static string? ValidatePdf(string? contentType, long length, ReadOnlySpan<byte> head)
    {
        if (length <= 0) return "File is empty.";
        if (length > MaxMasterPlanBytes) return "File exceeds 15 MB.";
        if (!string.Equals(contentType, "application/pdf", StringComparison.OrdinalIgnoreCase)) return "Only PDF files are allowed.";
        if (head.Length < 4 || head[0] != 0x25 || head[1] != 0x50 || head[2] != 0x44 || head[3] != 0x46)
            return "File content is not a valid PDF.";
        return null;
    }

    public static string FileSizeLabel(long bytes) =>
        bytes >= 1024 * 1024 ? $"{bytes / 1024d / 1024d:0.#} MB" : $"{Math.Max(1, bytes / 1024d):0.#} KB";

    public static bool IsValidEmail(string? e) =>
        !string.IsNullOrWhiteSpace(e) && e.Length <= 200 && Regex.IsMatch(e, @"^[^@\s]+@[^@\s]+\.[^@\s]+$");

    public static bool IsValidPhone(string? p) =>
        !string.IsNullOrWhiteSpace(p) && p.Length <= 30 && Regex.IsMatch(p, @"^\+?[0-9][0-9 \-()]{6,28}$");
}
