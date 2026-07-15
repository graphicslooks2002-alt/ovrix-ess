using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Data;
using Ovrix.Api.Domain;
using Ovrix.Api.Dtos;

namespace Ovrix.Api.Services;

public class SaleException : Exception { public SaleException(string m) : base(m) { } }

public static class SaleRules { public const decimal DiscountLimitPct = 10m; }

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
    private readonly AuditService _audit;
    private readonly TaxEngine _tax;

    public SalePostingService(AppDbContext db, CostingService costing, StockService stock, AccountingService accounting, AuditService audit, TaxEngine tax)
    {
        _db = db; _costing = costing; _stock = stock; _accounting = accounting; _audit = audit; _tax = tax;
    }

    public async Task<SaleOrder> PostAsync(PostSaleRequest req, string? userName, bool discountApproved = false)
    {
        if (req.Lines is null || req.Lines.Count == 0)
            throw new SaleException("Sale has no lines.");
        var discountOverride = false;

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

            // Discount above the cashier limit needs manager approval (blueprint §8.3).
            if (l.LineDiscount > gross * SaleRules.DiscountLimitPct / 100m)
            {
                if (!discountApproved)
                    throw new SaleException($"Discount on {item.NameEn} exceeds {SaleRules.DiscountLimitPct}% — needs manager approval.");
                discountOverride = true;
            }

            var net = gross - l.LineDiscount;

            // Tax comes from the configurable engine, never a hard-coded rate (blueprint §13.1).
            var tr = await _tax.ResolveForItemAsync(item, TaxDocType.Sale, asOf, req.BranchId);
            decimal tax, revenue;
            if (tr.IsInclusive)
            {
                revenue = decimal.Round(net / (1 + tr.Rate / 100m), 4);   // strip tax out of the price
                tax = decimal.Round(net - revenue, 4);
            }
            else
            {
                revenue = net;
                tax = decimal.Round(net * tr.Rate / 100m, 4);
            }

            var cost = await _costing.ComputeUnitCostAsync(item.Id, asOf);

            var line = new SaleLine
            {
                SaleOrderId = order.Id,
                ItemId = item.Id,
                Qty = l.Qty,
                UnitPrice = unitPrice,
                LineDiscount = l.LineDiscount,
                TaxRatePct = tr.Rate,
                TaxAmount = tax,
                LineTotal = decimal.Round(tr.IsInclusive ? net : net + tax, 4),
                TaxRuleId = tr.RuleId,
                TaxRuleVersion = tr.Version,
                UnitCostSnapshot = cost.UnitCost,
                LineCost = decimal.Round(cost.UnitCost * l.Qty, 4),
                RecipeVersionSnapshot = cost.RecipeVersion,
            };
            order.Lines.Add(line);

            // SubTotal is tax-exclusive revenue + discount, so (SubTotal - DiscountTotal) is always net revenue.
            order.SubTotal += revenue + l.LineDiscount;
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

        // Issue stock FEFO across batches (blueprint §10.2): earliest expiry first, expired blocked.
        foreach (var (itemId, qty) in consumption)
        {
            var it = await _db.Items.FirstAsync(i => i.Id == itemId);
            List<FefoAllocation> allocations;
            try
            {
                allocations = await _stock.AllocateFefoAsync(itemId, warehouse.Id, qty, asOf, warehouse.AllowNegativeStock, it.NameEn);
            }
            catch (StockException ex) { throw new SaleException(ex.Message); }

            foreach (var a in allocations)
                _db.StockMovements.Add(new StockMovement
                {
                    ItemId = itemId,
                    WarehouseId = warehouse.Id,
                    Type = MovementType.SaleConsumption,
                    Qty = -a.Qty,
                    UnitCost = a.UnitCost,
                    BatchNo = a.BatchNo,
                    ExpiryDate = a.ExpiryDate,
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
        _audit.Add(userName, "Sale.Post", nameof(SaleOrder), order.Id,
            $"{order.Number} total {order.GrandTotal} profit {order.GrossProfit}", order.BranchId);
        if (discountOverride)
            _audit.Add(userName, "Sale.DiscountOverride", nameof(SaleOrder), order.Id,
                $"{order.Number} discount {order.DiscountTotal} approved above {SaleRules.DiscountLimitPct}%", order.BranchId);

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

    /// <summary>
    /// Reverse a posted sale (void / full return, blueprint §8.3). Posted docs are immutable, so this
    /// negates the original stock movements, posts a reversing journal, and marks the sale Cancelled.
    /// </summary>
    public async Task<SaleOrder> ReverseAsync(Guid saleId, string reason, string? user)
    {
        var sale = await _db.SaleOrders.FirstOrDefaultAsync(s => s.Id == saleId)
            ?? throw new SaleException("Sale not found.");
        if (sale.Status != SaleStatus.Posted) throw new SaleException($"Sale is {sale.Status}, cannot reverse.");

        var asOf = DateTime.UtcNow;
        await using var tx = await _db.Database.BeginTransactionAsync();

        // Put stock back: negate the original consumption movements.
        var moves = await _db.StockMovements
            .Where(m => m.SourceDocType == nameof(SaleOrder) && m.SourceDocId == sale.Id && m.Type == MovementType.SaleConsumption)
            .ToListAsync();
        foreach (var m in moves)
            _db.StockMovements.Add(new StockMovement
            {
                ItemId = m.ItemId, WarehouseId = m.WarehouseId, Type = MovementType.CustomerReturn,
                Qty = -m.Qty, UnitCost = m.UnitCost, BatchNo = m.BatchNo, ExpiryDate = m.ExpiryDate,
                SourceDocType = nameof(SaleOrder), SourceDocId = sale.Id, BusinessDate = asOf, CreatedBy = user
            });

        await _accounting.ReverseDocumentAsync(nameof(SaleOrder), sale.Id, $"Reversal of {sale.Number}: {reason}", user, asOf);

        if (sale.CashShiftId is Guid sid)
        {
            var shift = await _db.CashShifts.FirstOrDefaultAsync(s => s.Id == sid && s.Status == ShiftStatus.Open);
            if (shift is not null) shift.ExpectedCash = (shift.ExpectedCash ?? shift.OpeningFloat) - sale.GrandTotal;
        }

        sale.Status = SaleStatus.Cancelled;
        _audit.Add(user, "Sale.Reverse", nameof(SaleOrder), sale.Id, $"{sale.Number} reversed: {reason}", sale.BranchId);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return sale;
    }

    private async Task<string> NextNumberAsync(DateTime date)
    {
        var day = date.ToString("yyyyMMdd");
        var count = await _db.SaleOrders.CountAsync(s => s.Number.StartsWith($"S-{day}-"));
        return $"S-{day}-{count + 1:D4}";
    }
}
