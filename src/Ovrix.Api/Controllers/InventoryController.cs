using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Data;
using Ovrix.Api.Domain;
using Ovrix.Api.Dtos;
using Ovrix.Api.Services;

namespace Ovrix.Api.Controllers;

[ApiController]
[Route("api/inventory")]
[Authorize]
public class InventoryController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly AccountingService _accounting;
    private readonly AuditService _audit;
    private readonly StockService _stock;
    public InventoryController(AppDbContext db, AccountingService accounting, AuditService audit, StockService stock)
    { _db = db; _accounting = accounting; _audit = audit; _stock = stock; }

    /// <summary>Batch-level on-hand with FEFO expiry status (blueprint §10.2).</summary>
    [HttpGet("batches")]
    public async Task<IActionResult> Batches([FromQuery] Guid warehouseId, [FromQuery] int nearDays = 14)
    {
        var now = DateTime.UtcNow;
        var items = await _db.Items.Include(i => i.StockUom).Where(i => i.TrackStock).ToListAsync();
        var rows = new List<object>();
        foreach (var it in items)
            foreach (var b in (await _stock.BatchBalancesAsync(it.Id, warehouseId)).Where(x => x.Qty > 0))
            {
                var status = b.ExpiryDate == null ? "None"
                    : b.ExpiryDate.Value.Date < now.Date ? "Expired"
                    : b.ExpiryDate.Value.Date <= now.AddDays(nearDays).Date ? "NearExpiry" : "OK";
                rows.Add(new { it.Sku, Item = it.NameEn, b.BatchNo, b.ExpiryDate, b.Qty, Uom = it.StockUom!.Code, Status = status });
            }
        return Ok(rows);
    }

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
        var item = await _db.Items.FirstOrDefaultAsync(i => i.Id == r.ItemId);
        if (item is null) return NotFound(new { message = "Item not found." });

        // Valuation basis: explicit unit cost, else the item's latest cost.
        var unitCost = r.UnitCost > 0 ? r.UnitCost : item.LatestCost;
        var value = Math.Abs(r.Qty) * unitCost;

        await using var tx = await _db.Database.BeginTransactionAsync();

        _db.StockMovements.Add(new StockMovement
        {
            ItemId = r.ItemId, WarehouseId = r.WarehouseId, Type = r.Type,
            Qty = r.Qty, UnitCost = unitCost, BatchNo = r.BatchNo, ExpiryDate = r.ExpiryDate,
            SourceDocType = "ManualAdjust", BusinessDate = DateTime.UtcNow, CreatedBy = User.Identity?.Name
        });

        // GRN receipt refreshes the item latest cost (purchase-price change recosts products).
        if (r.Type == MovementType.GrnReceipt && r.UnitCost > 0)
            item.LatestCost = r.UnitCost;

        // Accounting per POSTING_MATRIX.md §2-§5.
        var postings = r.Type switch
        {
            MovementType.GrnReceipt => new List<Posting> { new(Coa.Inventory, value, 0), new(Coa.AccountsPayable, 0, value) },
            MovementType.OpeningStock => new List<Posting> { new(Coa.Inventory, value, 0), new(Coa.OpeningEquity, 0, value) },
            MovementType.Wastage => new List<Posting> { new(Coa.WastageExpense, value, 0), new(Coa.Inventory, 0, value) },
            MovementType.Adjustment => r.Qty > 0
                ? new List<Posting> { new(Coa.Inventory, value, 0), new(Coa.InventoryAdjustment, 0, value) }
                : new List<Posting> { new(Coa.InventoryAdjustment, value, 0), new(Coa.Inventory, 0, value) },
            _ => new List<Posting>()
        };
        if (postings.Count > 0 && value > 0)
            await _accounting.PostAsync($"{r.Type} {item.Sku}", "StockMovement", null, null, postings, User.Identity?.Name);

        _audit.Add(User.Identity?.Name, $"Stock.{r.Type}", "StockMovement", r.ItemId, $"{item.Sku} qty {r.Qty} @ {unitCost}");
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return Ok(new { message = "Stock movement recorded." });
    }
}
