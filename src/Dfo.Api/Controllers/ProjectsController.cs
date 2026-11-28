using System.Security.Claims;
using System.Text.Json;
using Dfo.Application;
using Dfo.Domain;
using Dfo.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

[ApiController]
[Route("api/v1")]
public class ProjectsController(DfoDbContext db, IConfiguration cfg) : ControllerBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private string? Uid => User.FindFirstValue(ClaimTypes.NameIdentifier);

    // ---------- DTOs (shapes mirror the frontend models) ----------
    public record UnitTypeDto(string? Id, string? Type, string? TypeAr, decimal MinAreaSqm, decimal MaxAreaSqm, string? Bedrooms, decimal StartingPrice);
    public record PaymentPlanDto(string? Id, string? Name, string? NameAr, decimal DownPaymentPercent, decimal InstallmentYears,
                                 decimal? DeliveryDiscountPercent, string? Summary, string? SummaryAr);
    public record DeveloperInfoDto(string? Name, bool Verified, string? EstablishedYear, int CompletedProjects, string? Headquarters,
                                   string? Overview, string? OverviewAr, string? Phone, string? Email);

    public record ProjectCreateDto(
        string? Name, string? NameAr, string? Developer, DeveloperInfoDto? DeveloperInfo, string? Location, string? ExactAddress,
        string? CompoundArea, string? Status, decimal StartingPrice, decimal MaxPrice, string? Summary, string? SummaryAr,
        string? Description, string? DescriptionAr, string? Image, List<string>? Gallery, List<UnitTypeDto>? UnitTypes,
        List<string>? Amenities, List<PaymentPlanDto>? PaymentPlans, string? DeliveryDate, decimal TotalAreaAcres, bool Featured);

    /// <summary>Partial update: only the properties present (non-null) are applied.</summary>
    public record ProjectPatchDto(
        string? Name, string? NameAr, string? Developer, DeveloperInfoDto? DeveloperInfo, string? Location, string? ExactAddress,
        string? CompoundArea, string? Status, decimal? StartingPrice, decimal? MaxPrice, string? Summary, string? SummaryAr,
        string? Description, string? DescriptionAr, string? Image, List<string>? Gallery, List<UnitTypeDto>? UnitTypes,
        List<string>? Amenities, List<PaymentPlanDto>? PaymentPlans, string? DeliveryDate, decimal? TotalAreaAcres, bool? Featured);

    public record FeatureDto(bool Featured);
    public record InquiryDto(string? FullName, string? Email, string? Phone, string? InterestedUnitType, string? PreferredContactMethod, string? Message);

    // ---------- Public ----------
    [HttpGet("projects")]
    public async Task<IActionResult> List([FromQuery] string? q, [FromQuery] string? status, [FromQuery] bool? featured,
                                          [FromQuery] int? cursor, [FromQuery] int? limit)
        => await ListCore(q, status, featured, cursor, limit, 20, 50);

    [HttpGet("projects/{idOrSlug}")]
    public async Task<IActionResult> Get(string idOrSlug)
    {
        var p = await FindByIdOrSlug(idOrSlug);
        return Ok(new { data = Shape(p) });
    }

    [HttpPost("projects/{id:guid}/inquiries")]
    [EnableRateLimiting("chat")]
    public async Task<IActionResult> Inquire(Guid id, InquiryDto d)
    {
        var p = await db.Projects.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id)
                ?? throw ApiException.NotFound("Project not found.");
        var name = d.FullName?.Trim() ?? "";
        if (name.Length < 2 || name.Length > 100) throw ApiException.BadRequest("Full name must be 2-100 characters.");
        if (!ProjectRules.IsValidEmail(d.Email?.Trim())) throw ApiException.BadRequest("A valid email is required.");
        if (!ProjectRules.IsValidPhone(d.Phone?.Trim())) throw ApiException.BadRequest("A valid phone number is required.");
        var msg = d.Message?.Trim() ?? "";
        if (msg.Length > 2000) throw ApiException.BadRequest("Message must be at most 2000 characters.");
        var method = (d.PreferredContactMethod ?? "phone").Trim().ToLowerInvariant();
        if (!ProjectRules.ContactMethods.Contains(method)) throw ApiException.BadRequest("Preferred contact method must be phone, email or whatsapp.");
        var unit = d.InterestedUnitType?.Trim() ?? "";
        if (unit.Length > 100) throw ApiException.BadRequest("Interested unit type is too long.");

        var inq = new ProjectInquiry
        {
            ProjectId = p.Id, UserId = Uid, ProjectName = p.Name, DeveloperName = p.Developer, FullName = name,
            Email = d.Email!.Trim(), Phone = d.Phone!.Trim(), InterestedUnitType = unit, PreferredContactMethod = method, Message = msg
        };
        db.ProjectInquiries.Add(inq);
        await db.SaveChangesAsync();
        return Created($"/api/v1/admin/project-inquiries", new { data = ShapeInquiry(inq) });
    }

    [HttpGet("projects/{id:guid}/master-plan")]
    public async Task<IActionResult> MasterPlan(Guid id)
    {
        var p = await db.Projects.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id)
                ?? throw ApiException.NotFound("Project not found.");
        if (p.MasterPlanPath is null) throw ApiException.NotFound("This project has no master plan.");
        var root = Root();
        var path = Path.GetFullPath(Path.Combine(root, p.MasterPlanPath));
        if (!path.StartsWith(root) || !System.IO.File.Exists(path)) throw ApiException.NotFound("File missing.");
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(path, "application/pdf");   // inline so it opens in a browser tab
    }

    // ---------- Admin ----------
    [Authorize(Policy = "Admin"), HttpGet("admin/projects")]
    public async Task<IActionResult> AdminList([FromQuery] string? q, [FromQuery] string? status, [FromQuery] bool? featured,
                                               [FromQuery] int? cursor, [FromQuery] int? limit)
        => await ListCore(q, status, featured, cursor, limit, 50, 200);

    [Authorize(Policy = "Admin"), HttpPost("admin/projects")]
    public async Task<IActionResult> Create(ProjectCreateDto d)
    {
        var p = new Project();
        Apply(p, d.Name, d.NameAr, d.Developer, d.DeveloperInfo, d.Location, d.ExactAddress, d.CompoundArea, d.Status,
              d.StartingPrice, d.MaxPrice, d.Summary, d.SummaryAr, d.Description, d.DescriptionAr, d.Image, d.Gallery,
              d.UnitTypes, d.Amenities, d.PaymentPlans, d.DeliveryDate, d.TotalAreaAcres, d.Featured);
        Require(p.Name, "Name"); Require(p.Developer, "Developer"); Require(p.Location, "Location");
        ValidatePrices(p);
        var baseSlug = ProjectRules.Slugify(p.Name);
        var existing = await db.Projects.Where(x => x.Slug.StartsWith(baseSlug)).Select(x => x.Slug).ToListAsync();
        p.Slug = ProjectRules.UniqueSlug(baseSlug, existing.Contains);
        db.Projects.Add(p);
        Audit("project.create", p.Id, $"{p.Name} ({p.Developer})");
        await db.SaveChangesAsync();
        return Created($"/api/v1/projects/{p.Id}", new { data = Shape(p) });
    }

    [Authorize(Policy = "Admin"), HttpPut("admin/projects/{id:guid}")]
    public async Task<IActionResult> Update(Guid id, ProjectPatchDto d)
    {
        var p = await db.Projects.FirstOrDefaultAsync(x => x.Id == id) ?? throw ApiException.NotFound("Project not found.");
        Apply(p, d.Name, d.NameAr, d.Developer, d.DeveloperInfo, d.Location, d.ExactAddress, d.CompoundArea, d.Status,
              d.StartingPrice, d.MaxPrice, d.Summary, d.SummaryAr, d.Description, d.DescriptionAr, d.Image, d.Gallery,
              d.UnitTypes, d.Amenities, d.PaymentPlans, d.DeliveryDate, d.TotalAreaAcres, d.Featured);
        Require(p.Name, "Name"); Require(p.Developer, "Developer"); Require(p.Location, "Location");
        ValidatePrices(p);
        p.UpdatedAt = DateTime.UtcNow;   // slug is stable on rename so existing links keep working
        Audit("project.update", p.Id, p.Name);
        await db.SaveChangesAsync();
        return Ok(new { data = Shape(p) });
    }

    [Authorize(Policy = "Admin"), HttpDelete("admin/projects/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var p = await db.Projects.FirstOrDefaultAsync(x => x.Id == id) ?? throw ApiException.NotFound("Project not found.");
        var file = p.MasterPlanPath;
        db.Projects.Remove(p);
        Audit("project.delete", p.Id, p.Name);
        await db.SaveChangesAsync();
        TryDeleteFile(file);
        return NoContent();
    }

    [Authorize(Policy = "Admin"), HttpPost("admin/projects/{id:guid}/feature")]
    public async Task<IActionResult> Feature(Guid id, FeatureDto d)
    {
        var p = await db.Projects.FirstOrDefaultAsync(x => x.Id == id) ?? throw ApiException.NotFound("Project not found.");
        p.Featured = d.Featured; p.UpdatedAt = DateTime.UtcNow;
        Audit(d.Featured ? "project.feature" : "project.unfeature", p.Id, p.Name);
        await db.SaveChangesAsync();
        return Ok(new { data = new { p.Id, p.Featured } });
    }

    [Authorize(Policy = "Admin"), HttpPost("admin/projects/{id:guid}/master-plan")]
    [RequestSizeLimit(ProjectRules.MaxMasterPlanBytes + 1024 * 1024)]
    public async Task<IActionResult> UploadMasterPlan(Guid id, IFormFile file)
    {
        var p = await db.Projects.FirstOrDefaultAsync(x => x.Id == id) ?? throw ApiException.NotFound("Project not found.");
        if (file is null) throw ApiException.BadRequest("File is required.");
        var head = new byte[4];
        await using (var peek = file.OpenReadStream())
            await peek.ReadAsync(head);
        var error = ProjectRules.ValidatePdf(file.ContentType, file.Length, head);
        if (error is not null) throw ApiException.BadRequest(error);

        var dir = Path.Combine(Root(), "projects");
        Directory.CreateDirectory(dir);
        var stored = Path.Combine("projects", $"{Guid.NewGuid():N}.pdf");   // never trust the client name on disk
        await using (var fs = System.IO.File.Create(Path.Combine(Root(), stored)))
            await file.CopyToAsync(fs);

        var old = p.MasterPlanPath;
        p.MasterPlanPath = stored;
        p.MasterPlanFileName = Path.GetFileName(file.FileName) is { Length: > 0 } n ? (n.Length > 200 ? n[..200] : n) : "master-plan.pdf";
        p.MasterPlanSizeBytes = file.Length;
        p.MasterPlanUploadedAt = DateTime.UtcNow;
        p.UpdatedAt = DateTime.UtcNow;
        Audit("project.masterplan", p.Id, p.MasterPlanFileName);
        await db.SaveChangesAsync();
        TryDeleteFile(old);
        return Ok(new { data = Shape(p) });
    }

    [Authorize(Policy = "Admin"), HttpGet("admin/project-inquiries")]
    public async Task<IActionResult> Inquiries([FromQuery] Guid? projectId, [FromQuery] int? cursor, [FromQuery] int? limit)
    {
        var q = db.ProjectInquiries.AsNoTracking().AsQueryable();
        if (projectId is { } pid) q = q.Where(i => i.ProjectId == pid);
        var total = await q.CountAsync();
        var skip = Math.Max(cursor ?? 0, 0); var take = Math.Clamp(limit ?? 50, 1, 200);
        var page = await q.OrderByDescending(i => i.SubmittedAt).Skip(skip).Take(take).ToListAsync();
        return Ok(new { data = page.Select(ShapeInquiry), meta = new { total, nextCursor = skip + take < total ? (int?)(skip + take) : null } });
    }

    // ---------- helpers ----------
    private async Task<IActionResult> ListCore(string? q, string? status, bool? featured, int? cursor, int? limit, int defTake, int maxTake)
    {
        var query = db.Projects.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!ProjectStatuses.IsValid(status)) throw ApiException.BadRequest("Unknown project status.");
            query = query.Where(p => p.Status == status);
        }
        if (featured is { } f) query = query.Where(p => p.Featured == f);
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(p => p.Name.Contains(q) || p.NameAr.Contains(q) || p.Developer.Contains(q)
                                  || p.Location.Contains(q) || p.CompoundArea.Contains(q));
        var total = await query.CountAsync();
        var skip = Math.Max(cursor ?? 0, 0); var take = Math.Clamp(limit ?? defTake, 1, maxTake);
        var items = await query.OrderByDescending(p => p.Featured).ThenByDescending(p => p.CreatedAt).Skip(skip).Take(take).ToListAsync();
        return Ok(new { data = items.Select(Shape), meta = new { total, nextCursor = skip + take < total ? (int?)(skip + take) : null } });
    }

    private async Task<Project> FindByIdOrSlug(string idOrSlug)
    {
        var p = Guid.TryParse(idOrSlug, out var gid)
            ? await db.Projects.AsNoTracking().FirstOrDefaultAsync(x => x.Id == gid)
            : await db.Projects.AsNoTracking().FirstOrDefaultAsync(x => x.Slug == idOrSlug.ToLowerInvariant());
        return p ?? throw ApiException.NotFound("Project not found.");
    }

    private static void Require(string s, string field)
    {
        if (string.IsNullOrWhiteSpace(s)) throw ApiException.BadRequest($"{field} is required.");
    }

    private static void ValidatePrices(Project p)
    {
        if (p.StartingPrice < 0 || p.MaxPrice < 0) throw ApiException.BadRequest("Prices cannot be negative.");
        if (p.MaxPrice < p.StartingPrice) throw ApiException.BadRequest("Max price cannot be lower than the starting price.");
        if (p.TotalAreaAcres < 0) throw ApiException.BadRequest("Total area cannot be negative.");
    }

    private static string Clip(string? s, int max, string field)
    {
        var t = s?.Trim() ?? "";
        if (t.Length > max) throw ApiException.BadRequest($"{field} must be at most {max} characters.");
        return t;
    }

    // Applies non-null values onto the entity (used for both create and partial update).
    private static void Apply(Project p, string? name, string? nameAr, string? developer, DeveloperInfoDto? info, string? location,
        string? address, string? compound, string? status, decimal? start, decimal? max, string? summary, string? summaryAr,
        string? desc, string? descAr, string? image, List<string>? gallery, List<UnitTypeDto>? units, List<string>? amenities,
        List<PaymentPlanDto>? plans, string? delivery, decimal? acres, bool? featured)
    {
        if (name is not null) p.Name = Clip(name, 200, "Name");
        if (nameAr is not null) p.NameAr = Clip(nameAr, 200, "Arabic name");
        if (developer is not null) p.Developer = Clip(developer, 200, "Developer");
        if (location is not null) p.Location = Clip(location, 200, "Location");
        if (address is not null) p.ExactAddress = Clip(address, 400, "Address");
        if (compound is not null) p.CompoundArea = Clip(compound, 200, "Compound");
        if (status is not null)
        {
            if (!ProjectStatuses.IsValid(status)) throw ApiException.BadRequest("Status must be New Launch, Under Construction, Ready to Move or Delivered.");
            p.Status = status;
        }
        if (start is { } s) p.StartingPrice = s;
        if (max is { } m) p.MaxPrice = m;
        if (summary is not null) p.Summary = Clip(summary, 1000, "Summary");
        if (summaryAr is not null) p.SummaryAr = Clip(summaryAr, 1000, "Arabic summary");
        if (desc is not null) p.Description = Clip(desc, 8000, "Description");
        if (descAr is not null) p.DescriptionAr = Clip(descAr, 8000, "Arabic description");
        if (image is not null) p.Image = Clip(image, 2048, "Image");
        if (delivery is not null) p.DeliveryDate = Clip(delivery, 50, "Delivery date");
        if (acres is { } a) p.TotalAreaAcres = a;
        if (featured is { } f) p.Featured = f;

        if (info is not null)
            p.DeveloperInfoJson = JsonSerializer.Serialize(new DeveloperInfoDto(
                Clip(info.Name, 200, "Developer name"), info.Verified, Clip(info.EstablishedYear, 10, "Established year"),
                Math.Max(info.CompletedProjects, 0), Clip(info.Headquarters, 200, "Headquarters"),
                Clip(info.Overview, 2000, "Developer overview"), Clip(info.OverviewAr, 2000, "Developer overview (ar)"),
                Clip(info.Phone, 40, "Developer phone"), Clip(info.Email, 200, "Developer email")), Json);
        if (gallery is not null)
        {
            if (gallery.Count > 30) throw ApiException.BadRequest("A project can have at most 30 gallery images.");
            p.GalleryJson = JsonSerializer.Serialize(gallery.Select(g => Clip(g, 2048, "Gallery image")).Where(g => g.Length > 0), Json);
        }
        if (amenities is not null)
        {
            if (amenities.Count > 60) throw ApiException.BadRequest("Too many amenities.");
            p.AmenitiesJson = JsonSerializer.Serialize(amenities.Select(x => Clip(x, 200, "Amenity")).Where(x => x.Length > 0), Json);
        }
        if (units is not null)
        {
            if (units.Count > 30) throw ApiException.BadRequest("Too many unit types.");
            p.UnitTypesJson = JsonSerializer.Serialize(units.Select(u =>
            {
                if (u.MinAreaSqm < 0 || u.MaxAreaSqm < u.MinAreaSqm || u.StartingPrice < 0)
                    throw ApiException.BadRequest("Invalid unit type area or price.");
                return new UnitTypeDto(NewId(u.Id), Clip(u.Type, 100, "Unit type"), Clip(u.TypeAr, 100, "Unit type (ar)"),
                    u.MinAreaSqm, u.MaxAreaSqm, Clip(u.Bedrooms, 50, "Bedrooms"), u.StartingPrice);
            }), Json);
        }
        if (plans is not null)
        {
            if (plans.Count > 20) throw ApiException.BadRequest("Too many payment plans.");
            p.PaymentPlansJson = JsonSerializer.Serialize(plans.Select(x =>
            {
                if (x.DownPaymentPercent is < 0 or > 100 || x.InstallmentYears < 0 || x.DeliveryDiscountPercent is < 0 or > 100)
                    throw ApiException.BadRequest("Invalid payment plan percentages or years.");
                return new PaymentPlanDto(NewId(x.Id), Clip(x.Name, 100, "Plan name"), Clip(x.NameAr, 100, "Plan name (ar)"),
                    x.DownPaymentPercent, x.InstallmentYears, x.DeliveryDiscountPercent, Clip(x.Summary, 500, "Plan summary"),
                    Clip(x.SummaryAr, 500, "Plan summary (ar)"));
            }), Json);
        }
    }

    private static string NewId(string? id) => string.IsNullOrWhiteSpace(id) ? Guid.NewGuid().ToString("N")[..12] : id.Trim();

    private static T Parse<T>(string json, T fallback)
    {
        try { return JsonSerializer.Deserialize<T>(json, Json) ?? fallback; } catch { return fallback; }
    }

    private static object Shape(Project p) => new
    {
        id = p.Id, p.Slug, p.Name, p.NameAr, p.Developer,
        developerInfo = Parse<JsonElement?>(p.DeveloperInfoJson, null) ?? JsonSerializer.SerializeToElement(new { }),
        p.Location, p.ExactAddress, p.CompoundArea, p.Status,
        p.StartingPrice, p.MaxPrice, p.Summary, p.SummaryAr, p.Description, p.DescriptionAr, p.Image,
        gallery = Parse(p.GalleryJson, new List<string>()),
        masterPlanPdf = p.MasterPlanPath is null ? null : new
        {
            fileName = p.MasterPlanFileName ?? "master-plan.pdf",
            fileSizeLabel = ProjectRules.FileSizeLabel(p.MasterPlanSizeBytes ?? 0),
            mimeType = "application/pdf",
            dataUrl = $"/api/v1/projects/{p.Id}/master-plan",   // a download URL, not base64
            uploadedAt = p.MasterPlanUploadedAt
        },
        unitTypes = Parse(p.UnitTypesJson, new List<UnitTypeDto>()),
        amenities = Parse(p.AmenitiesJson, new List<string>()),
        paymentPlans = Parse(p.PaymentPlansJson, new List<PaymentPlanDto>()),
        p.DeliveryDate, p.TotalAreaAcres, p.Featured
    };

    private static object ShapeInquiry(ProjectInquiry i) => new
    {
        i.Id, i.ProjectId, i.ProjectName, i.DeveloperName, i.FullName, i.Email, i.Phone, i.InterestedUnitType,
        i.PreferredContactMethod, i.Message, i.SubmittedAt
    };

    private string Root() => Path.GetFullPath(cfg["Storage:PrivatePath"] ?? Path.Combine(AppContext.BaseDirectory, "App_Data", "private"));

    private void TryDeleteFile(string? relative)
    {
        if (string.IsNullOrEmpty(relative)) return;
        try
        {
            var root = Root();
            var path = Path.GetFullPath(Path.Combine(root, relative));
            if (path.StartsWith(root) && System.IO.File.Exists(path)) System.IO.File.Delete(path);
        }
        catch { /* best effort */ }
    }

    private void Audit(string action, Guid id, string details) =>
        db.AuditLogs.Add(new AuditLog
        {
            ActorId = Uid ?? "", Action = action, TargetType = "project", TargetId = id.ToString(), Details = details,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
        });
}
