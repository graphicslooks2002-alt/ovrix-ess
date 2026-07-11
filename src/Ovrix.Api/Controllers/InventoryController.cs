using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Data;
using Ovrix.Api.Domain;
using Ovrix.Api.Dtos;

namespace Ovrix.Api.Controllers;

[ApiController]
[Route("api/inventory")]
[Authorize]
public class InventoryController : ControllerBase
{
    private readonly AppDbContext _db;
    public InventoryController(AppDbContext db) => _db = db;

    /// <summary>Stock balances derived from the immutable ledger (blueprint 10.1).</summary>
    [HttpGet("balances")]
    public async Task<ActionResult<List<StockBalanceRow>>> Balances([FromQuery] Guid warehouseId)
    {
        var rows = await _db.StockMovements
            .Where(m => m.WarehouseId == warehouseId)
            .GroupBy(m => m.ItemId)
            .Select(g => new { ItemId = g.Key, Balance = g.Sum(x => x.Qty) })
            .ToListAsync();

        var items = await _db.Items.Include(i => i.StockUom).ToDictionaryAsync(i => i.Id);
        return rows
            .Where(r => items.ContainsKey(r.ItemId))
            .Select(r => new StockBalanceRow(r.ItemId, items[r.ItemId].Sku, items[r.ItemId].NameEn, r.Balance, items[r.ItemId].StockUom!.Code))
            .OrderBy(r => r.NameEn)
            .ToList();
    }

    [HttpGet("movements")]
    public async Task<IActionResult> Movements([FromQuery] Guid itemId, [FromQuery] Guid warehouseId) =>
        Ok(await _db.StockMovements
            .Where(m => m.ItemId == itemId && m.WarehouseId == warehouseId)
            .OrderByDescending(m => m.BusinessDate)
            .Select(m => new { m.Id, Type = m.Type.ToString(), m.Qty, m.UnitCost, m.SourceDocType, m.BusinessDate })
            .ToListAsync());

    /// <summary>Manual receipt / adjustment (GRN, opening, wastage). Writes one immutable movement.</summary>
    [HttpPost("adjust")]
    [Authorize(Roles = "Admin,Manager,StoreKeeper")]
    public async Task<IActionResult> Adjust(StockAdjustRequest r)
    {
        if (r.Qty == 0) return BadRequest(new { message = "Qty cannot be zero." });
        _db.StockMovements.Add(new StockMovement
        {
            ItemId = r.ItemId, WarehouseId = r.WarehouseId, Type = r.Type,
            Qty = r.Qty, UnitCost = r.UnitCost, SourceDocType = "ManualAdjust",
            BusinessDate = DateTime.UtcNow, CreatedBy = User.Identity?.Name
        });

        // GRN receipt refreshes the item latest cost (blueprint: purchase-price change recosts products).
        if (r.Type == MovementType.GrnReceipt && r.UnitCost > 0)
        {
            var item = await _db.Items.FirstOrDefaultAsync(i => i.Id == r.ItemId);
            if (item is not null) item.LatestCost = r.UnitCost;
        }

        await _db.SaveChangesAsync();
        return Ok(new { message = "Stock movement recorded." });
    }
}
