using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Data;
using Ovrix.Api.Domain;
using Ovrix.Api.Dtos;
using Ovrix.Api.Services;

namespace Ovrix.Api.Controllers;

[ApiController]
[Route("api/catalog")]
[Authorize]
public class CatalogController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly CostingService _costing;
    public CatalogController(AppDbContext db, CostingService costing) { _db = db; _costing = costing; }

    [HttpGet("uoms")]
    public async Task<IActionResult> Uoms() =>
        Ok(await _db.Uoms.Select(u => new { u.Id, u.Code, u.Name }).ToListAsync());

    [HttpGet("items")]
    public async Task<IActionResult> Items([FromQuery] ItemType? type, [FromQuery] bool sellable = false)
    {
        var q = _db.Items.Include(i => i.StockUom).Where(i => i.IsActive);
        if (type is not null) q = q.Where(i => i.Type == type);
        // "sellable" = things a POS can ring up: finished products + resale items.
        if (sellable) q = q.Where(i => i.Type == ItemType.Finished || i.Type == ItemType.Resale);
        return Ok(await q.Select(i => new
        {
            i.Id, i.Sku, i.NameEn, i.NameUr, Type = i.Type.ToString(),
            i.SellingPrice, i.StandardCost, i.LatestCost, i.TaxRatePct,
            Uom = i.StockUom!.Code
        }).ToListAsync());
    }

    [HttpPost("items")]
    [Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> CreateItem(CreateItemRequest r)
    {
        if (await _db.Items.AnyAsync(i => i.Sku == r.Sku))
            return Conflict(new { message = $"SKU {r.Sku} already exists." });
        var item = new Item
        {
            Sku = r.Sku, NameEn = r.NameEn, NameUr = r.NameUr, Type = r.Type, StockUomId = r.StockUomId,
            SellingPrice = r.SellingPrice, StandardCost = r.StandardCost, LatestCost = r.LatestCost,
            TaxRatePct = r.TaxRatePct, TrackStock = r.TrackStock, CreatedBy = User.Identity?.Name
        };
        _db.Items.Add(item);
        await _db.SaveChangesAsync();
        return Ok(new { item.Id });
    }

    /// <summary>Costing + profitability view for a product (blueprint 3 core outcome, 7.4-7.5).</summary>
    [HttpGet("items/{id}/costing")]
    public async Task<IActionResult> Costing(Guid id, [FromQuery] decimal? price)
    {
        var item = await _db.Items.FirstOrDefaultAsync(i => i.Id == id);
        if (item is null) return NotFound();

        var cost = await _costing.ComputeUnitCostAsync(id, DateTime.UtcNow);
        var sell = price ?? item.SellingPrice;                 // tax-exclusive selling price
        var grossProfit = sell - cost.UnitCost;
        var marginPct = sell > 0 ? decimal.Round(grossProfit / sell * 100m, 2) : 0m;

        return Ok(new
        {
            item.Id, item.Sku, item.NameEn,
            SellingPrice = sell,
            UnitCost = cost.UnitCost,
            RecipeVersion = cost.RecipeVersion,
            GrossProfit = decimal.Round(grossProfit, 4),
            MarginPct = marginPct,
            BreakEvenPrice = cost.UnitCost,
            item.TaxRatePct
        });
    }

    [HttpGet("items/{id}/recipe")]
    public async Task<IActionResult> Recipe(Guid id)
    {
        var recipe = await _db.Recipes.Include(r => r.Lines).ThenInclude(l => l.ComponentItem)
            .Where(r => r.ItemId == id && r.Status != RecipeStatus.Draft)
            .OrderByDescending(r => r.Version).FirstOrDefaultAsync();
        if (recipe is null) return NotFound(new { message = "No active recipe." });
        return Ok(new
        {
            recipe.Id, recipe.Version, Status = recipe.Status.ToString(),
            recipe.EffectiveFrom, recipe.EffectiveTo, recipe.ApprovedBy,
            Lines = recipe.Lines.Select(l => new
            {
                l.ComponentItemId, Component = l.ComponentItem!.NameEn, l.Qty, l.WastagePct
            })
        });
    }

    /// <summary>New recipe version, locked immediately (MVP). Old versions retained, never overwritten (blueprint 7.2).</summary>
    [HttpPost("recipes")]
    [Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> CreateRecipe(CreateRecipeRequest r)
    {
        var lastVersion = await _db.Recipes.Where(x => x.ItemId == r.ItemId)
            .OrderByDescending(x => x.Version).Select(x => (int?)x.Version).FirstOrDefaultAsync() ?? 0;

        // Close the previous open version's effective window.
        var prev = await _db.Recipes.Where(x => x.ItemId == r.ItemId && x.EffectiveTo == null)
            .OrderByDescending(x => x.Version).FirstOrDefaultAsync();
        if (prev is not null) prev.EffectiveTo = r.EffectiveFrom;

        var recipe = new Recipe
        {
            ItemId = r.ItemId, Version = lastVersion + 1, Status = RecipeStatus.Locked,
            EffectiveFrom = r.EffectiveFrom, ApprovedBy = User.Identity?.Name, ApprovedAt = DateTime.UtcNow,
            CreatedBy = User.Identity?.Name
        };
        foreach (var l in r.Lines)
            recipe.Lines.Add(new RecipeLine { RecipeId = recipe.Id, ComponentItemId = l.ComponentItemId, Qty = l.Qty, WastagePct = l.WastagePct });
        _db.Recipes.Add(recipe);
        await _db.SaveChangesAsync();
        return Ok(new { recipe.Id, recipe.Version });
    }
}
