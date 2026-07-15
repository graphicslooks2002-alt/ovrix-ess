using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Data;
using Ovrix.Api.Domain;
using Ovrix.Api.Dtos;

namespace Ovrix.Api.Services;

public class ProductionException : Exception { public ProductionException(string m) : base(m) { } }

/// <summary>
/// Central-kitchen production (blueprint §12): plan → release (issue materials FEFO into WIP) →
/// complete (receive output at actual batch cost, capture yield/wastage variance).
/// </summary>
public class ProductionService
{
    private readonly AppDbContext _db;
    private readonly StockService _stock;
    private readonly CostingService _costing;
    private readonly AccountingService _accounting;
    private readonly AuditService _audit;

    public ProductionService(AppDbContext db, StockService stock, CostingService costing, AccountingService accounting, AuditService audit)
    { _db = db; _stock = stock; _costing = costing; _accounting = accounting; _audit = audit; }

    public async Task<ProductionOrder> CreateAsync(CreateProductionRequest req, string? user)
    {
        if (req.PlannedQty <= 0) throw new ProductionException("Planned quantity must be > 0.");
        var item = await _db.Items.FirstOrDefaultAsync(i => i.Id == req.ItemId)
            ?? throw new ProductionException("Output item not found.");

        var recipe = await ActiveRecipeAsync(item.Id, DateTime.UtcNow)
            ?? throw new ProductionException($"{item.NameEn} has no active recipe to produce from.");

        var std = await _costing.ComputeUnitCostAsync(item.Id, DateTime.UtcNow);
        var order = new ProductionOrder
        {
            Number = await NextAsync(), ItemId = item.Id, WarehouseId = req.WarehouseId, BranchId = req.BranchId,
            PlannedQty = req.PlannedQty, PlannedDate = req.PlannedDate ?? DateTime.UtcNow,
            RecipeVersion = recipe.Version, StandardUnitCost = std.UnitCost,
            Status = ProductionStatus.Planned, CreatedBy = user,
        };
        _db.ProductionOrders.Add(order);
        _audit.Add(user, "Production.Create", nameof(ProductionOrder), order.Id,
            $"{order.Number} plan {order.PlannedQty} x {item.NameEn} (recipe v{recipe.Version})", req.BranchId);
        await _db.SaveChangesAsync();
        return order;
    }

    /// <summary>Release: issue the recipe's material requirement FEFO and charge it to WIP.</summary>
    public async Task<ProductionOrder> ReleaseAsync(Guid id, string? user)
    {
        var order = await _db.ProductionOrders.Include(o => o.Item).FirstOrDefaultAsync(o => o.Id == id)
            ?? throw new ProductionException("Production order not found.");
        if (order.Status != ProductionStatus.Planned)
            throw new ProductionException($"Order is {order.Status}, cannot release.");

        var warehouse = await _db.Warehouses.FirstAsync(w => w.Id == order.WarehouseId);
        var asOf = DateTime.UtcNow;
        var recipe = await ActiveRecipeAsync(order.ItemId, asOf)
            ?? throw new ProductionException("No active recipe.");

        await using var tx = await _db.Database.BeginTransactionAsync();
        decimal wip = 0;

        foreach (var line in recipe.Lines)
        {
            // Gross requirement includes standard wastage (blueprint §7.4).
            var required = order.PlannedQty * line.Qty * (1 + line.WastagePct / 100m);
            var comp = await _db.Items.FirstAsync(i => i.Id == line.ComponentItemId);

            List<FefoAllocation> allocations;
            try
            {
                allocations = await _stock.AllocateFefoAsync(comp.Id, warehouse.Id, required, asOf, warehouse.AllowNegativeStock, comp.NameEn);
            }
            catch (StockException ex) { throw new ProductionException(ex.Message); }

            foreach (var a in allocations)
            {
                wip += a.Qty * a.UnitCost;
                _db.StockMovements.Add(new StockMovement
                {
                    ItemId = comp.Id, WarehouseId = warehouse.Id, Type = MovementType.ProductionIssue,
                    Qty = -a.Qty, UnitCost = a.UnitCost, BatchNo = a.BatchNo, ExpiryDate = a.ExpiryDate,
                    SourceDocType = nameof(ProductionOrder), SourceDocId = order.Id,
                    BusinessDate = asOf, CreatedBy = user,
                });
            }
        }

        order.WipCost = decimal.Round(wip, 4);
        order.Status = ProductionStatus.Released;
        order.ReleasedAt = asOf;

        // POSTING_MATRIX §11: Dr WIP / Cr Inventory.
        await _accounting.PostAsync($"Production issue {order.Number}", nameof(ProductionOrder), order.Id, order.BranchId,
            new List<Posting> { new(Coa.Wip, order.WipCost, 0), new(Coa.Inventory, 0, order.WipCost) }, user, asOf);
        _audit.Add(user, "Production.Release", nameof(ProductionOrder), order.Id,
            $"{order.Number} materials issued, WIP {order.WipCost}", order.BranchId);

        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return order;
    }

    /// <summary>Complete: receive the actual output at actual batch cost and record yield/variance.</summary>
    public async Task<ProductionOrder> CompleteAsync(Guid id, CompleteProductionRequest req, string? user)
    {
        var order = await _db.ProductionOrders.Include(o => o.Item).FirstOrDefaultAsync(o => o.Id == id)
            ?? throw new ProductionException("Production order not found.");
        if (order.Status != ProductionStatus.Released)
            throw new ProductionException($"Order is {order.Status}, cannot complete.");
        if (req.ActualOutputQty <= 0) throw new ProductionException("Actual output must be > 0.");
        if (req.Quality == QualityStatus.Rejected)
            throw new ProductionException("Batch rejected by quality — cannot receive into stock.");

        var asOf = DateTime.UtcNow;
        await using var tx = await _db.Database.BeginTransactionAsync();

        order.ActualOutputQty = req.ActualOutputQty;
        order.ActualWastageQty = req.ActualWastageQty;
        order.LabourMinutes = req.LabourMinutes;
        order.Line = req.Line;
        order.Shift = req.Shift;
        order.Quality = req.Quality;
        order.VarianceReason = req.VarianceReason;
        order.BatchNo = string.IsNullOrWhiteSpace(req.BatchNo) ? order.Number : req.BatchNo;
        order.ManufactureDate = asOf;
        order.ExpiryDate = req.ExpiryDate;

        // Actual batch cost: all WIP lands on whatever actually came out, so a poor yield shows up
        // as a higher unit cost instead of a hidden loss (§7.6, §12.4).
        order.ActualUnitCost = decimal.Round(order.WipCost / order.ActualOutputQty, 4);
        order.YieldPct = decimal.Round(order.ActualOutputQty / order.PlannedQty * 100m, 2);
        order.CostVariance = decimal.Round((order.ActualUnitCost - order.StandardUnitCost) * order.ActualOutputQty, 4);
        order.Status = ProductionStatus.Completed;
        order.CompletedAt = asOf;

        _db.StockMovements.Add(new StockMovement
        {
            ItemId = order.ItemId, WarehouseId = order.WarehouseId, Type = MovementType.ProductionReceipt,
            Qty = order.ActualOutputQty, UnitCost = order.ActualUnitCost,
            BatchNo = order.BatchNo, ExpiryDate = order.ExpiryDate,
            SourceDocType = nameof(ProductionOrder), SourceDocId = order.Id,
            BusinessDate = asOf, CreatedBy = user,
        });

        // POSTING_MATRIX §12: Dr Inventory / Cr WIP at actual batch cost — WIP nets to zero.
        await _accounting.PostAsync($"Production receipt {order.Number}", nameof(ProductionOrder), order.Id, order.BranchId,
            new List<Posting> { new(Coa.Inventory, order.WipCost, 0), new(Coa.Wip, 0, order.WipCost) }, user, asOf);
        _audit.Add(user, "Production.Complete", nameof(ProductionOrder), order.Id,
            $"{order.Number} output {order.ActualOutputQty} yield {order.YieldPct}% unit cost {order.ActualUnitCost} variance {order.CostVariance}", order.BranchId);

        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return order;
    }

    private Task<Recipe?> ActiveRecipeAsync(Guid itemId, DateTime asOf) =>
        _db.Recipes.Include(r => r.Lines)
            .Where(r => r.ItemId == itemId && r.Status != RecipeStatus.Draft
                        && r.EffectiveFrom <= asOf && (r.EffectiveTo == null || r.EffectiveTo >= asOf))
            .OrderByDescending(r => r.Version).FirstOrDefaultAsync();

    private async Task<string> NextAsync()
    {
        var day = DateTime.UtcNow.ToString("yyyyMMdd");
        var n = await _db.ProductionOrders.CountAsync(x => x.Number.StartsWith($"PRD-{day}-"));
        return $"PRD-{day}-{n + 1:D4}";
    }
}
