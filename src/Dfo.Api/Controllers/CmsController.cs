using System.Security.Claims;
using Dfo.Application;
using Dfo.Domain;
using Dfo.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

/// <summary>Admin-managed site content: banners, home page sections and static pages.</summary>
[ApiController]
[Route("api/v1")]
public class CmsController(DfoDbContext db) : ControllerBase
{
    private const int MaxItems = 200;   // per content type; this is hand-written marketing copy, not a data feed
    private string Uid => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public record VisibilityDto(bool Visible);

    // ---------- Public ----------
    /// <summary>Only what visitors may see: active banners and sections, published pages.</summary>
    [AllowAnonymous, HttpGet("cms")]
    public async Task<IActionResult> Published() => Ok(new
    {
        data = new
        {
            banners = (await db.CmsBanners.AsNoTracking().Where(x => x.Active).OrderByDescending(x => x.CreatedAt).ToListAsync()).Select(Shape),
            sections = (await db.CmsSections.AsNoTracking().Where(x => x.Active).OrderBy(x => x.DisplayOrder).ThenBy(x => x.CreatedAt).ToListAsync()).Select(Shape),
            pages = (await db.CmsPages.AsNoTracking().Where(x => x.Published).OrderBy(x => x.CreatedAt).ToListAsync()).Select(Shape)
        }
    });

    // ---------- Admin ----------
    [Authorize(Policy = "Admin"), HttpGet("admin/cms")]
    public async Task<IActionResult> All() => Ok(new
    {
        data = new
        {
            banners = (await db.CmsBanners.AsNoTracking().OrderByDescending(x => x.CreatedAt).ToListAsync()).Select(Shape),
            sections = (await db.CmsSections.AsNoTracking().OrderBy(x => x.DisplayOrder).ThenBy(x => x.CreatedAt).ToListAsync()).Select(Shape),
            pages = (await db.CmsPages.AsNoTracking().OrderByDescending(x => x.CreatedAt).ToListAsync()).Select(Shape)
        }
    });

    // ----- Banners -----
    public record BannerDto(string? Title, string? TitleAr, string? Subtitle, string? SubtitleAr, string? CtaLabel, string? CtaLabelAr,
                            string? CtaAction, string? CtaTargetSlug, string? Theme, string? Placement, bool Active);

    [Authorize(Policy = "Admin"), HttpPost("admin/cms/banners")]
    public async Task<IActionResult> AddBanner(BannerDto d)
    {
        await RequireRoom(db.CmsBanners);
        var x = new CmsBanner();
        Apply(x, d);
        db.CmsBanners.Add(x);
        Audit("cms.banner.create", x.Id, x.Title);
        await db.SaveChangesAsync();
        return Created("/api/v1/admin/cms", new { data = Shape(x) });
    }

    [Authorize(Policy = "Admin"), HttpPut("admin/cms/banners/{id:guid}")]
    public async Task<IActionResult> UpdateBanner(Guid id, BannerDto d)
    {
        var x = await Find(db.CmsBanners, id);
        Apply(x, d);
        x.UpdatedAt = DateTime.UtcNow;
        Audit("cms.banner.update", id, x.Title);
        await db.SaveChangesAsync();
        return Ok(new { data = Shape(x) });
    }

    [Authorize(Policy = "Admin"), HttpPatch("admin/cms/banners/{id:guid}/visibility")]
    public async Task<IActionResult> ShowBanner(Guid id, VisibilityDto d)
    {
        var x = await Find(db.CmsBanners, id);
        x.Active = d.Visible; x.UpdatedAt = DateTime.UtcNow;
        Audit(d.Visible ? "cms.banner.show" : "cms.banner.hide", id, x.Title);
        await db.SaveChangesAsync();
        return Ok(new { data = Shape(x) });
    }

    [Authorize(Policy = "Admin"), HttpDelete("admin/cms/banners/{id:guid}")]
    public async Task<IActionResult> DeleteBanner(Guid id)
    {
        var x = await Find(db.CmsBanners, id);
        db.CmsBanners.Remove(x);
        Audit("cms.banner.delete", id, x.Title);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ----- Sections -----
    public record SectionDto(string? Eyebrow, string? EyebrowAr, string? Title, string? TitleAr, string? Body, string? BodyAr,
                             string? HighlightMetric, string? Icon, int DisplayOrder, bool Active);

    [Authorize(Policy = "Admin"), HttpPost("admin/cms/sections")]
    public async Task<IActionResult> AddSection(SectionDto d)
    {
        await RequireRoom(db.CmsSections);
        var x = new CmsSection();
        Apply(x, d);
        db.CmsSections.Add(x);
        Audit("cms.section.create", x.Id, x.Title);
        await db.SaveChangesAsync();
        return Created("/api/v1/admin/cms", new { data = Shape(x) });
    }

    [Authorize(Policy = "Admin"), HttpPut("admin/cms/sections/{id:guid}")]
    public async Task<IActionResult> UpdateSection(Guid id, SectionDto d)
    {
        var x = await Find(db.CmsSections, id);
        Apply(x, d);
        x.UpdatedAt = DateTime.UtcNow;
        Audit("cms.section.update", id, x.Title);
        await db.SaveChangesAsync();
        return Ok(new { data = Shape(x) });
    }

    [Authorize(Policy = "Admin"), HttpPatch("admin/cms/sections/{id:guid}/visibility")]
    public async Task<IActionResult> ShowSection(Guid id, VisibilityDto d)
    {
        var x = await Find(db.CmsSections, id);
        x.Active = d.Visible; x.UpdatedAt = DateTime.UtcNow;
        Audit(d.Visible ? "cms.section.show" : "cms.section.hide", id, x.Title);
        await db.SaveChangesAsync();
        return Ok(new { data = Shape(x) });
    }

    [Authorize(Policy = "Admin"), HttpDelete("admin/cms/sections/{id:guid}")]
    public async Task<IActionResult> DeleteSection(Guid id)
    {
        var x = await Find(db.CmsSections, id);
        db.CmsSections.Remove(x);
        Audit("cms.section.delete", id, x.Title);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ----- Static pages -----
    public record PageDto(string? Slug, string? Title, string? TitleAr, string? Summary, string? SummaryAr,
                          string? Content, string? ContentAr, bool ShowInFooter, bool Published);

    [Authorize(Policy = "Admin"), HttpPost("admin/cms/pages")]
    public async Task<IActionResult> AddPage(PageDto d)
    {
        await RequireRoom(db.CmsPages);
        var x = new CmsPage();
        await Apply(x, d);
        db.CmsPages.Add(x);
        Audit("cms.page.create", x.Id, $"/page/{x.Slug}");
        await db.SaveChangesAsync();
        return Created("/api/v1/admin/cms", new { data = Shape(x) });
    }

    [Authorize(Policy = "Admin"), HttpPut("admin/cms/pages/{id:guid}")]
    public async Task<IActionResult> UpdatePage(Guid id, PageDto d)
    {
        var x = await Find(db.CmsPages, id);
        await Apply(x, d);
        x.UpdatedAt = DateTime.UtcNow;
        Audit("cms.page.update", id, $"/page/{x.Slug}");
        await db.SaveChangesAsync();
        return Ok(new { data = Shape(x) });
    }

    [Authorize(Policy = "Admin"), HttpPatch("admin/cms/pages/{id:guid}/visibility")]
    public async Task<IActionResult> PublishPage(Guid id, VisibilityDto d)
    {
        var x = await Find(db.CmsPages, id);
        x.Published = d.Visible; x.UpdatedAt = DateTime.UtcNow;
        Audit(d.Visible ? "cms.page.publish" : "cms.page.unpublish", id, $"/page/{x.Slug}");
        await db.SaveChangesAsync();
        return Ok(new { data = Shape(x) });
    }

    [Authorize(Policy = "Admin"), HttpDelete("admin/cms/pages/{id:guid}")]
    public async Task<IActionResult> DeletePage(Guid id)
    {
        var x = await Find(db.CmsPages, id);
        db.CmsPages.Remove(x);
        Audit("cms.page.delete", id, $"/page/{x.Slug}");
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- validation ----------
    private static void Apply(CmsBanner x, BannerDto d)
    {
        x.Title = Required(d.Title, 200, "Title");
        x.TitleAr = Optional(d.TitleAr, 200, "Arabic title") ?? x.Title;
        x.Subtitle = Optional(d.Subtitle, 500, "Subtitle") ?? "";
        x.SubtitleAr = Optional(d.SubtitleAr, 500, "Arabic subtitle") ?? x.Subtitle;
        x.CtaLabel = Optional(d.CtaLabel, 80, "Button label");
        x.CtaLabelAr = Optional(d.CtaLabelAr, 80, "Arabic button label") ?? x.CtaLabel;
        x.CtaAction = OneOf(d.CtaAction ?? "none", CmsRules.CtaActions, "ctaAction");
        x.CtaTargetSlug = null;
        if (x.CtaAction == "page")
        {
            var slug = CmsRules.Slug(d.CtaTargetSlug);
            if (slug.Length == 0) throw ApiException.BadRequest("Choose the page the button should open.");
            x.CtaTargetSlug = slug;
        }
        x.Theme = OneOf(d.Theme ?? "slate", CmsRules.Themes, "theme");
        x.Placement = OneOf(d.Placement ?? "top_announcement", CmsRules.Placements, "placement");
        x.Active = d.Active;
    }

    private static void Apply(CmsSection x, SectionDto d)
    {
        x.Title = Required(d.Title, 200, "Title");
        x.TitleAr = Optional(d.TitleAr, 200, "Arabic title") ?? x.Title;
        x.Eyebrow = Optional(d.Eyebrow, 80, "Eyebrow") ?? "";
        x.EyebrowAr = Optional(d.EyebrowAr, 80, "Arabic eyebrow") ?? x.Eyebrow;
        x.Body = Required(d.Body, 4000, "Body");
        x.BodyAr = Optional(d.BodyAr, 4000, "Arabic body") ?? x.Body;
        x.HighlightMetric = Optional(d.HighlightMetric, 80, "Highlight");
        x.Icon = Optional(d.Icon, 50, "Icon") ?? "info";
        if (d.DisplayOrder is < 0 or > 10000) throw ApiException.BadRequest("Display order must be between 0 and 10000.");
        x.DisplayOrder = d.DisplayOrder;
        x.Active = d.Active;
    }

    private async Task Apply(CmsPage x, PageDto d)
    {
        x.Title = Required(d.Title, 200, "Title");
        x.TitleAr = Optional(d.TitleAr, 200, "Arabic title") ?? x.Title;
        var slug = CmsRules.Slug(string.IsNullOrWhiteSpace(d.Slug) ? x.Title : d.Slug);
        if (slug.Length == 0) throw ApiException.BadRequest("Enter a page address using English letters or digits.");
        if (await db.CmsPages.AnyAsync(p => p.Slug == slug && p.Id != x.Id))
            throw ApiException.Conflict($"Another page already uses /page/{slug}.");
        x.Slug = slug;
        x.Summary = Optional(d.Summary, 500, "Summary") ?? "";
        x.SummaryAr = Optional(d.SummaryAr, 500, "Arabic summary") ?? x.Summary;
        x.Content = Required(d.Content, 50_000, "Content");
        x.ContentAr = Optional(d.ContentAr, 50_000, "Arabic content") ?? x.Content;
        x.ShowInFooter = d.ShowInFooter;
        x.Published = d.Published;
    }

    private static string? Optional(string? s, int max, string label)
    {
        var t = s?.Trim();
        if (string.IsNullOrEmpty(t)) return null;
        return t.Length <= max ? t : throw ApiException.BadRequest($"{label} must be at most {max} characters.");
    }

    private static string Required(string? s, int max, string label) =>
        Optional(s, max, label) ?? throw ApiException.BadRequest($"{label} is required.");

    private static string OneOf(string value, string[] allowed, string field) =>
        allowed.Contains(value) ? value : throw ApiException.BadRequest($"{field} must be one of: {string.Join(", ", allowed)}.");

    // ---------- shaping & helpers ----------
    private static DateTime Utc(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc);

    private static object Shape(CmsBanner x) => new
    {
        x.Id, x.Title, x.TitleAr, x.Subtitle, x.SubtitleAr, x.CtaLabel, x.CtaLabelAr, x.CtaAction, x.CtaTargetSlug,
        x.Theme, x.Placement, x.Active, updatedAt = Utc(x.UpdatedAt)
    };

    private static object Shape(CmsSection x) => new
    {
        x.Id, x.Eyebrow, x.EyebrowAr, x.Title, x.TitleAr, x.Body, x.BodyAr, x.HighlightMetric, x.Icon, x.DisplayOrder,
        x.Active, updatedAt = Utc(x.UpdatedAt)
    };

    private static object Shape(CmsPage x) => new
    {
        x.Id, x.Slug, x.Title, x.TitleAr, x.Summary, x.SummaryAr, x.Content, x.ContentAr, x.ShowInFooter, x.Published,
        updatedAt = Utc(x.UpdatedAt)
    };

    private static async Task<T> Find<T>(DbSet<T> set, Guid id) where T : class =>
        await set.FindAsync(id) ?? throw ApiException.NotFound("Content not found.");

    private static async Task RequireRoom<T>(DbSet<T> set) where T : class
    {
        if (await set.CountAsync() >= MaxItems) throw ApiException.Conflict($"At most {MaxItems} items of this kind are allowed.");
    }

    private void Audit(string action, Guid id, string details) =>
        db.AuditLogs.Add(new AuditLog
        {
            ActorId = Uid, Action = action, TargetType = "cms", TargetId = id.ToString(), Details = details,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
        });
}
