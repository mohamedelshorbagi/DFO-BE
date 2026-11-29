using System.Security.Claims;
using Dfo.Domain;
using Dfo.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;

[ApiController]
[Route("api/v1")]
public class ImagesController(DfoDbContext db, MediaUrlSigner signer, PropertyShaper shaper, IConfiguration cfg) : ControllerBase
{
    private const long MaxFileBytes = 8 * 1024 * 1024;
    private const int MaxFilesPerRequest = 10;
    private const long MaxPixels = 40_000_000;      // decompression-bomb guard: a small file can decode to a huge bitmap
    private const int HiEdge = 1600, LoEdge = 480;

    private string Uid => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private string Root => Path.GetFullPath(cfg["Media:Path"] ?? Path.Combine(AppContext.BaseDirectory, "App_Data", "media"));

    // ---------- Upload ----------
    [Authorize(Policy = "Owner"), HttpPost("properties/{propertyId:guid}/images")]
    [RequestSizeLimit(MaxFilesPerRequest * MaxFileBytes + 1024 * 64)]
    public async Task<IActionResult> Upload(Guid propertyId, [FromForm] List<IFormFile> files, CancellationToken ct)
    {
        var p = await OwnProperty(propertyId, includeImages: true);
        if (p.Status == ListingStatus.Archived) throw ApiException.Conflict("Archived listings cannot be edited.");
        if (files is null || files.Count == 0) throw ApiException.BadRequest("No files uploaded.");
        if (files.Count > MaxFilesPerRequest) throw ApiException.BadRequest($"At most {MaxFilesPerRequest} files per request.");

        var max = (await db.Settings.AsNoTracking().FirstOrDefaultAsync(ct))?.MaxImagesPerListing ?? 15;
        if (p.Images.Count + files.Count > max) throw ApiException.BadRequest($"A listing can have at most {max} images.");

        Directory.CreateDirectory(Root);
        var written = new List<string>();
        var added = new List<PropertyImage>();
        try
        {
            var order = p.Images.Count == 0 ? 0 : p.Images.Max(i => i.SortOrder) + 1;
            foreach (var f in files)
            {
                if (f.Length == 0) throw ApiException.BadRequest($"'{f.FileName}' is empty.");
                if (f.Length > MaxFileBytes) throw ApiException.BadRequest($"'{f.FileName}' exceeds 8 MB.");

                var key = Guid.NewGuid().ToString("N");
                var (w, h) = await Process(f, key, written, ct);
                var img = new PropertyImage
                {
                    PropertyId = p.Id, StorageKey = key, Width = w, Height = h,
                    SortOrder = order++, IsCover = p.Images.Count + added.Count == 0
                };
                added.Add(img);
            }
            db.PropertyImages.AddRange(added);
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            foreach (var path in written) { try { System.IO.File.Delete(path); } catch { /* best effort cleanup */ } }
            throw;
        }

        // No p.Images.AddRange here: after SaveChanges, EF's relationship fix-up has already added them.
        return Created($"/api/v1/properties/{p.Id}", new { data = await shaper.One(p) });
    }

    /// <summary>Decode, validate, strip metadata, re-encode. The client's bytes are never stored or served as-is.</summary>
    private async Task<(int w, int h)> Process(IFormFile f, string key, List<string> written, CancellationToken ct)
    {
        using var ms = new MemoryStream();
        await f.CopyToAsync(ms, ct);
        ms.Position = 0;

        using var codec = SKCodec.Create(ms);   // reads the header only: nothing is decoded yet
        if (codec is null) throw ApiException.BadRequest($"'{f.FileName}' is not a valid image.");

        if (codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp))
            throw ApiException.BadRequest("Only JPEG, PNG or WebP images are allowed.");
        var info = codec.Info;
        if ((long)info.Width * info.Height > MaxPixels) throw ApiException.BadRequest("Image dimensions are too large.");
        var swap = codec.EncodedOrigin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var (ow, oh) = swap ? (info.Height, info.Width) : (info.Width, info.Height);
        if (ow < 400 || oh < 300) throw ApiException.BadRequest("Image must be at least 400x300 pixels.");

        using var decoded = SKBitmap.Decode(codec, new SKImageInfo(info.Width, info.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        if (decoded is null) throw ApiException.BadRequest($"'{f.FileName}' is corrupt.");

        using var oriented = Orient(decoded, codec.EncodedOrigin, ow, oh);
        // JPEG re-encoding writes no EXIF/ICC/XMP, so GPS and camera serials are dropped.
        await Save(oriented, HiEdge, 85, Path.Combine(Root, $"{key}.hi.jpg"), written, ct);
        await Save(oriented, LoEdge, 60, Path.Combine(Root, $"{key}.lo.jpg"), written, ct);
        return (ow, oh);
    }

    /// <summary>Applies the EXIF orientation onto an opaque white canvas (transparent PNGs would otherwise turn black as JPEG).</summary>
    private static SKBitmap Orient(SKBitmap src, SKEncodedOrigin o, int w, int h)
    {
        var m = o switch
        {
            SKEncodedOrigin.TopRight    => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.BottomLeft  => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.LeftTop     => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop    => new SKMatrix(0, -1, w, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, w, -1, 0, h, 0, 0, 1),
            SKEncodedOrigin.LeftBottom  => new SKMatrix(0, 1, 0, -1, 0, h, 0, 0, 1),
            _ => SKMatrix.Identity
        };
        var dst = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Opaque));
        using var canvas = new SKCanvas(dst);
        canvas.Clear(SKColors.White);
        canvas.SetMatrix(m);
        canvas.DrawBitmap(src, 0, 0);
        return dst;
    }

    private static async Task Save(SKBitmap src, int edge, int quality, string path, List<string> written, CancellationToken ct)
    {
        var scale = Math.Min(1.0, (double)edge / Math.Max(src.Width, src.Height));   // keeps aspect ratio, never upscales
        var (w, h) = (Math.Max(1, (int)Math.Round(src.Width * scale)), Math.Max(1, (int)Math.Round(src.Height * scale)));
        using var resized = src.Resize(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Opaque), new SKSamplingOptions(SKCubicResampler.Mitchell))
            ?? throw ApiException.BadRequest("Image could not be processed.");
        using var image = SKImage.FromBitmap(resized);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, quality);
        written.Add(path);
        await System.IO.File.WriteAllBytesAsync(path, data.ToArray(), ct);
    }

    // ---------- Manage ----------
    public record OrderDto(List<Guid> ImageIds);

    [Authorize(Policy = "Owner"), HttpPut("properties/{propertyId:guid}/images/order")]
    public async Task<IActionResult> Reorder(Guid propertyId, OrderDto dto)
    {
        var p = await OwnProperty(propertyId, true);
        if (dto.ImageIds.Count != p.Images.Count || dto.ImageIds.Distinct().Count() != dto.ImageIds.Count ||
            !dto.ImageIds.All(id => p.Images.Any(i => i.Id == id)))
            throw ApiException.BadRequest("imageIds must list every image of this listing exactly once.");
        for (var n = 0; n < dto.ImageIds.Count; n++) p.Images.First(i => i.Id == dto.ImageIds[n]).SortOrder = n;
        await db.SaveChangesAsync();
        return Ok(new { data = await shaper.One(p) });
    }

    [Authorize(Policy = "Owner"), HttpPut("properties/{propertyId:guid}/images/{imageId:guid}/cover")]
    public async Task<IActionResult> SetCover(Guid propertyId, Guid imageId)
    {
        var p = await OwnProperty(propertyId, true);
        if (p.Images.All(i => i.Id != imageId)) throw ApiException.NotFound("Image not found.");
        foreach (var i in p.Images) i.IsCover = i.Id == imageId;
        await db.SaveChangesAsync();
        return Ok(new { data = await shaper.One(p) });
    }

    [Authorize(Policy = "Owner"), HttpDelete("properties/{propertyId:guid}/images/{imageId:guid}")]
    public async Task<IActionResult> Delete(Guid propertyId, Guid imageId)
    {
        var p = await OwnProperty(propertyId, true);
        var img = p.Images.FirstOrDefault(i => i.Id == imageId) ?? throw ApiException.NotFound("Image not found.");
        db.PropertyImages.Remove(img);
        p.Images.Remove(img);
        if (img.IsCover && p.Images.Count > 0) p.Images.OrderBy(i => i.SortOrder).First().IsCover = true;
        await db.SaveChangesAsync();
        foreach (var suffix in new[] { "hi", "lo" })
        {
            try { System.IO.File.Delete(Path.Combine(Root, $"{img.StorageKey}.{suffix}.jpg")); } catch { /* orphan file is harmless */ }
        }
        return Ok(new { data = await shaper.One(p) });
    }

    // ---------- Serve (signed, expiring) ----------
    [AllowAnonymous, HttpGet("media/{id:guid}")]
    public async Task<IActionResult> Serve(Guid id, [FromQuery] string q, [FromQuery] long exp, [FromQuery] string sig)
    {
        // Same 404 for bad signature and missing image, so ids can't be probed.
        if (!signer.Valid(id, q, exp, sig)) throw ApiException.NotFound("Not found.");
        var key = await db.PropertyImages.AsNoTracking().Where(i => i.Id == id).Select(i => i.StorageKey).FirstOrDefaultAsync()
                  ?? throw ApiException.NotFound("Not found.");
        var path = Path.GetFullPath(Path.Combine(Root, $"{key}.{(q == "high" ? "hi" : "lo")}.jpg"));
        if (!path.StartsWith(Root) || !System.IO.File.Exists(path)) throw ApiException.NotFound("Not found.");
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Cache-Control"] = "private, max-age=300";
        return PhysicalFile(path, "image/jpeg");
    }

    private async Task<Property> OwnProperty(Guid id, bool includeImages)
    {
        var q = db.Properties.AsQueryable();
        if (includeImages) q = q.Include(p => p.Images);
        return await q.FirstOrDefaultAsync(p => p.Id == id && p.OwnerId == Uid)
               ?? throw ApiException.NotFound("Property not found.");   // 404 for someone else's listing, too
    }
}
