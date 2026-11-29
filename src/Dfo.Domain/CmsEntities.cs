namespace Dfo.Domain;

/// <summary>A site banner: the thin announcement bar above the page, or a promo card on the home page.</summary>
public class CmsBanner
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public string TitleAr { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string SubtitleAr { get; set; } = "";
    public string? CtaLabel { get; set; }
    public string? CtaLabelAr { get; set; }
    public string CtaAction { get; set; } = "none";
    public string? CtaTargetSlug { get; set; }          // static page to open when CtaAction is "page"
    public string Theme { get; set; } = "slate";
    public string Placement { get; set; } = "top_announcement";
    public bool Active { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>An informational card on the home page.</summary>
public class CmsSection
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Eyebrow { get; set; } = "";
    public string EyebrowAr { get; set; } = "";
    public string Title { get; set; } = "";
    public string TitleAr { get; set; } = "";
    public string Body { get; set; } = "";
    public string BodyAr { get; set; } = "";
    public string? HighlightMetric { get; set; }
    public string Icon { get; set; } = "info";
    public int DisplayOrder { get; set; }
    public bool Active { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>A static page served at /page/{slug}.</summary>
public class CmsPage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Slug { get; set; } = "";
    public string Title { get; set; } = "";
    public string TitleAr { get; set; } = "";
    public string Summary { get; set; } = "";
    public string SummaryAr { get; set; } = "";
    public string Content { get; set; } = "";           // plain text; the frontend never renders it as HTML
    public string ContentAr { get; set; } = "";
    public bool ShowInFooter { get; set; }
    public bool Published { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
