using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Data;
using Ovrix.Api.Domain;

namespace Ovrix.Api.Services;

public class StockException : Exception { public StockException(string m) : base(m) { } }

public record BatchBalance(string? BatchNo, DateTime? ExpiryDate, decimal Qty, decimal UnitCost);
public record FefoAllocation(string? BatchNo, DateTime? ExpiryDate, decimal Qty, decimal UnitCost);

/// <summary>Derives balances from the immutable stock ledger and explodes recipes for consumption.</summary>
public class StockService
{
    private readonly AppDbContext _db;
    public StockService(AppDbContext db) => _db = db;

    public async Task<decimal> BalanceAsync(Guid itemId, Guid warehouseId) =>
        await _db.StockMovements
            .Where(m => m.ItemId == itemId && m.WarehouseId == warehouseId)
            .SumAsync(m => (decimal?)m.Qty) ?? 0m;

    /// <summary>Net on-hand per (batch, expiry) for an item in a warehouse.</summary>
    public async Task<List<BatchBalance>> BatchBalancesAsync(Guid itemId, Guid warehouseId)
    {
        var moves = await _db.StockMovements
            .Where(m => m.ItemId == itemId && m.WarehouseId == warehouseId)
            .ToListAsync();
        return moves
            .GroupBy(m => new { m.BatchNo, m.ExpiryDate })
            .Select(g => new BatchBalance(
                g.Key.BatchNo, g.Key.ExpiryDate,
                g.Sum(x => x.Qty),
                // representative cost = latest positive receipt cost for the batch
                g.Where(x => x.Qty > 0).OrderByDescending(x => x.BusinessDate).Select(x => x.UnitCost).FirstOrDefault()))
            .Where(b => b.Qty != 0)
            .ToList();
    }

    /// <summary>
    /// Allocate a required quantity across batches First-Expired-First-Out (blueprint §10.2).
    /// Expired batches are skipped (never auto-consumed). Falls back to an untracked negative
    /// allocation only when the warehouse permits negative stock; otherwise throws.
    /// </summary>
    public async Task<List<FefoAllocation>> AllocateFefoAsync(
        Guid itemId, Guid warehouseId, decimal qty, DateTime asOf, bool allowNegative, string itemName)
    {
        var available = (await BatchBalancesAsync(itemId, warehouseId))
            .Where(b => b.Qty > 0)
            .Where(b => b.ExpiryDate == null || b.ExpiryDate.Value.Date >= asOf.Date)   // block expired
            .OrderBy(b => b.ExpiryDate ?? DateTime.MaxValue)                              // earliest expiry first
            .ToList();

        var result = new List<FefoAllocation>();
        var remaining = qty;
        foreach (var b in available)
        {
            if (remaining <= 0) break;
            var take = Math.Min(remaining, b.Qty);
            result.Add(new FefoAllocation(b.BatchNo, b.ExpiryDate, take, b.UnitCost));
            remaining -= take;
        }

        if (remaining > 0)
        {
            if (!allowNegative)
                throw new StockException(
                    $"Insufficient non-expired stock for {itemName}: short {remaining} in this warehouse.");
            var fallbackCost = available.LastOrDefault()?.UnitCost ?? 0m;
            result.Add(new FefoAllocation(null, null, remaining, fallbackCost));
        }
        return result;
    }

    /// <summary>
    /// Explode one sold line into the physical stock issues it causes.
    /// Finished/semi items with an active recipe consume their components; everything else
    /// consumes itself (resale, raw). Returns (itemId, qtyToConsume) pairs, one level deep per node.
    /// </summary>
    public async Task<List<(Guid itemId, decimal qty)>> ExplodeConsumptionAsync(Guid itemId, decimal qty, DateTime asOf)
    {
        var result = new List<(Guid, decimal)>();
        await ExplodeInternal(itemId, qty, asOf, result, new HashSet<Guid>());
        return result;
    }

    private async Task ExplodeInternal(Guid itemId, decimal qty, DateTime asOf,
        List<(Guid, decimal)> acc, HashSet<Guid> visited)
    {
        // Make-to-stock items are produced in batches, so a sale consumes the finished item itself
        // rather than re-exploding its recipe (which production already consumed).
        var item = await _db.Items.FirstOrDefaultAsync(i => i.Id == itemId);
        if (item is { MakeToStock: true })
        {
            acc.Add((itemId, qty));
            return;
        }

        var recipe = await _db.Recipes
            .Include(r => r.Lines)
            .Where(r => r.ItemId == itemId && r.Status != RecipeStatus.Draft
                        && r.EffectiveFrom <= asOf && (r.EffectiveTo == null || r.EffectiveTo >= asOf))
            .OrderByDescending(r => r.Version)
            .FirstOrDefaultAsync();

        if (recipe is null || !visited.Add(itemId))
        {
            acc.Add((itemId, qty));   // leaf: consume the item itself
            return;
        }

        foreach (var line in recipe.Lines)
        {
            var grossQty = qty * line.Qty * (1 + line.WastagePct / 100m);
            await ExplodeInternal(line.ComponentItemId, grossQty, asOf, acc, visited);
        }
        visited.Remove(itemId);
    }
}
