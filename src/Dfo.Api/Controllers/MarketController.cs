using Dfo.Application;
using Dfo.Domain;
using Dfo.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

/// <summary>Market figures derived from the published listings.</summary>
[ApiController]
[Route("api/v1/market")]
public class MarketController(DfoDbContext db) : ControllerBase
{
    [HttpGet("valuation")]
    public async Task<IActionResult> Valuation([FromQuery] string? city, [FromQuery] string? compound, [FromQuery] string? type, [FromQuery] double area)
    {
        if (string.IsNullOrWhiteSpace(city)) throw ApiException.BadRequest("city is required.");
        if (!double.IsFinite(area) || area is <= 0 or > 100_000) throw ApiException.BadRequest("area must be between 1 and 100000.");

        var rows = await db.Properties.AsNoTracking()
            .Where(p => p.Status == ListingStatus.Published && p.City == city)
            .OrderByDescending(p => p.CreatedAt).Take(2000)
            .Select(p => new { p.Compound, p.Type, p.Purpose, p.Price, p.Area })
            .ToListAsync();
        // Installment-takeover listings are distressed prices, so they are left out of the market estimate.
        var comparables = rows.Where(r => r.Purpose != Purpose.StrugglingToRepay)
            .Select(r => new Comparable(r.Compound, r.Type, r.Purpose == Purpose.Rent, r.Price, r.Area)).ToList();

        return Ok(new { data = ValuationRules.Estimate(comparables, compound, type, area) });
    }
}
