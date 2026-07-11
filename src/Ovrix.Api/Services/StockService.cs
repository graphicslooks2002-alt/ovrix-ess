using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Data;
using Ovrix.Api.Domain;

namespace Ovrix.Api.Services;

/// <summary>Derives balances from the immutable stock ledger and explodes recipes for consumption.</summary>
public class StockService
{
    private readonly AppDbContext _db;
    public StockService(AppDbContext db) => _db = db;

    public async Task<decimal> BalanceAsync(Guid itemId, Guid warehouseId) =>
        await _db.StockMovements
            .Where(m => m.ItemId == itemId && m.WarehouseId == warehouseId)
            .SumAsync(m => (decimal?)m.Qty) ?? 0m;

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
