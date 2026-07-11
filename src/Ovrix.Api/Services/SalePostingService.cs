using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Data;
using Ovrix.Api.Domain;
using Ovrix.Api.Dtos;

namespace Ovrix.Api.Services;

public class SaleException : Exception { public SaleException(string m) : base(m) { } }

/// <summary>
/// Posts a POS sale as one atomic transaction (blueprint 4, 7.7, 10.1):
/// computes a permanent cost/profit snapshot, writes immutable stock consumption movements
/// (exploding recipes), enforces the warehouse negative-stock policy, and updates the cash shift.
/// </summary>
public class SalePostingService
{
    private readonly AppDbContext _db;
    private readonly CostingService _costing;
    private readonly StockService _stock;
    private readonly AccountingService _accounting;

    public SalePostingService(AppDbContext db, CostingService costing, StockService stock, AccountingService accounting)
    {
        _db = db; _costing = costing; _stock = stock; _accounting = accounting;
    }

    public async Task<SaleOrder> PostAsync(PostSaleRequest req, string? userName)
    {
        if (req.Lines is null || req.Lines.Count == 0)
            throw new SaleException("Sale has no lines.");

        var warehouse = await _db.Warehouses.FirstOrDefaultAsync(w => w.Id == req.WarehouseId)
            ?? throw new SaleException("Warehouse not found.");
        var asOf = DateTime.UtcNow;

        var order = new SaleOrder
        {
            Number = await NextNumberAsync(asOf),
            BranchId = req.BranchId,
            WarehouseId = req.WarehouseId,
            CashShiftId = req.CashShiftId,
            Channel = req.Channel,
            Status = SaleStatus.Posted,
            BusinessDate = asOf,
            PostedAt = asOf,
            CreatedBy = userName,
        };

        // Aggregate physical consumption across all lines before touching the ledger.
        var consumption = new Dictionary<Guid, decimal>();

        foreach (var l in req.Lines)
        {
            var item = await _db.Items.FirstOrDefaultAsync(i => i.Id == l.ItemId)
                ?? throw new SaleException($"Item {l.ItemId} not found.");
            if (l.Qty <= 0) throw new SaleException($"Qty must be > 0 for {item.NameEn}.");

            var unitPrice = l.UnitPrice ?? item.SellingPrice;
            var gross = unitPrice * l.Qty;
            var net = gross - l.LineDiscount;
            var tax = decimal.Round(net * item.TaxRatePct / 100m, 4);
            var cost = await _costing.ComputeUnitCostAsync(item.Id, asOf);

            var line = new SaleLine
            {
                SaleOrderId = order.Id,
                ItemId = item.Id,
                Qty = l.Qty,
                UnitPrice = unitPrice,
                LineDiscount = l.LineDiscount,
                TaxRatePct = item.TaxRatePct,
                TaxAmount = tax,
                LineTotal = decimal.Round(net + tax, 4),
                UnitCostSnapshot = cost.UnitCost,
                LineCost = decimal.Round(cost.UnitCost * l.Qty, 4),
                RecipeVersionSnapshot = cost.RecipeVersion,
            };
            order.Lines.Add(line);

            order.SubTotal += gross;
            order.DiscountTotal += l.LineDiscount;
            order.TaxTotal += tax;
            order.CostTotal += line.LineCost;

            if (item.TrackStock)
                foreach (var (compId, qty) in await _stock.ExplodeConsumptionAsync(item.Id, l.Qty, asOf))
                    consumption[compId] = consumption.GetValueOrDefault(compId) + qty;
        }

        order.GrandTotal = decimal.Round(order.SubTotal - order.DiscountTotal + order.TaxTotal, 4);
        // Gross profit = net sale (excl output tax) - COGS (blueprint 7.5).
        order.GrossProfit = decimal.Round(order.SubTotal - order.DiscountTotal - order.CostTotal, 4);

        await using var tx = await _db.Database.BeginTransactionAsync();

        // Enforce negative-stock policy, then write immutable issue movements.
        foreach (var (itemId, qty) in consumption)
        {
            if (!warehouse.AllowNegativeStock)
            {
                var bal = await _stock.BalanceAsync(itemId, warehouse.Id);
                if (bal < qty)
                {
                    var it = await _db.Items.FirstAsync(i => i.Id == itemId);
                    throw new SaleException(
                        $"Insufficient stock for {it.NameEn}: need {qty}, have {bal} in {warehouse.Name}.");
                }
            }
            var unitCost = (await _costing.ComputeUnitCostAsync(itemId, asOf)).UnitCost;
            _db.StockMovements.Add(new StockMovement
            {
                ItemId = itemId,
                WarehouseId = warehouse.Id,
                Type = MovementType.SaleConsumption,
                Qty = -qty,
                UnitCost = unitCost,
                SourceDocType = nameof(SaleOrder),
                SourceDocId = order.Id,
                BusinessDate = asOf,
                CreatedBy = userName,
            });
        }

        _db.SaleOrders.Add(order);

        // Auto accounting (POSTING_MATRIX.md §1): revenue net of tax, inventory relieved at cost snapshot.
        var netSale = order.SubTotal - order.DiscountTotal;
        var postings = new List<Posting>
        {
            new(Coa.Cash, order.GrandTotal, 0),
            new(Coa.SalesRevenue, 0, netSale),
            new(Coa.OutputTax, 0, order.TaxTotal),
        };
        if (order.CostTotal != 0)
        {
            postings.Add(new Posting(Coa.Cogs, order.CostTotal, 0));
            postings.Add(new Posting(Coa.Inventory, 0, order.CostTotal));
        }
        await _accounting.PostAsync($"POS sale {order.Number}", nameof(SaleOrder), order.Id, order.BranchId, postings, userName, asOf);

        if (req.CashShiftId is Guid shiftId)
        {
            var shift = await _db.CashShifts.FirstOrDefaultAsync(s => s.Id == shiftId && s.Status == ShiftStatus.Open);
            if (shift is not null)
                shift.ExpectedCash = (shift.ExpectedCash ?? shift.OpeningFloat) + order.GrandTotal;
        }

        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return order;
    }

    private async Task<string> NextNumberAsync(DateTime date)
    {
        var day = date.ToString("yyyyMMdd");
        var count = await _db.SaleOrders.CountAsync(s => s.Number.StartsWith($"S-{day}-"));
        return $"S-{day}-{count + 1:D4}";
    }
}
