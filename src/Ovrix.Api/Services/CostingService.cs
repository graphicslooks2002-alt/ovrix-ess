using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Data;
using Ovrix.Api.Domain;

namespace Ovrix.Api.Services;

public record CostResult(decimal UnitCost, int? RecipeVersion);

/// <summary>
/// Product costing engine (blueprint 7.4). Explodes an active locked/approved recipe into
/// component costs, applying wastage. Semi-finished components recurse into their own recipe.
/// Items without a recipe fall back to latest/standard purchase cost.
/// </summary>
public class CostingService
{
    private readonly AppDbContext _db;
    public CostingService(AppDbContext db) => _db = db;

    public async Task<CostResult> ComputeUnitCostAsync(Guid itemId, DateTime asOf, HashSet<Guid>? visited = null)
    {
        visited ??= new HashSet<Guid>();
        var item = await _db.Items.FirstAsync(i => i.Id == itemId);

        // Guard against recursive/self-referential recipes.
        if (!visited.Add(itemId))
            return new CostResult(FallbackCost(item), null);

        var recipe = await ActiveRecipeAsync(itemId, asOf);
        if (recipe is null)
            return new CostResult(FallbackCost(item), null);

        decimal total = 0;
        foreach (var line in recipe.Lines)
        {
            var comp = await ComputeUnitCostAsync(line.ComponentItemId, asOf, visited);
            var grossQty = line.Qty * (1 + line.WastagePct / 100m);
            total += comp.UnitCost * grossQty;
        }
        visited.Remove(itemId);
        return new CostResult(decimal.Round(total, 4), recipe.Version);
    }

    private static decimal FallbackCost(Item item) => item.LatestCost > 0 ? item.LatestCost : item.StandardCost;

    private Task<Recipe?> ActiveRecipeAsync(Guid itemId, DateTime asOf) =>
        _db.Recipes
            .Include(r => r.Lines)
            .Where(r => r.ItemId == itemId
                        && r.Status != RecipeStatus.Draft
                        && r.EffectiveFrom <= asOf
                        && (r.EffectiveTo == null || r.EffectiveTo >= asOf))
            .OrderByDescending(r => r.Version)
            .FirstOrDefaultAsync();
}
