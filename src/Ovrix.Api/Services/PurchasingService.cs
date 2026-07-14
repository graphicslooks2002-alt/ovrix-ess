using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Data;
using Ovrix.Api.Domain;
using Ovrix.Api.Dtos;

namespace Ovrix.Api.Services;

public class PurchasingException : Exception { public PurchasingException(string m) : base(m) { } }

/// <summary>
/// Controlled purchasing chain (blueprint §11): PO -> GRN -> Supplier Invoice (three-way match) -> Payment.
/// GRN receives to a GRNI clearing account; the invoice clears GRNI, raises AP and books any price variance.
/// </summary>
public class PurchasingService
{
    private const decimal TolerancePct = 2m;   // three-way match rate tolerance (§11.2)
    private readonly AppDbContext _db;
    private readonly AccountingService _accounting;
    private readonly AuditService _audit;

    public PurchasingService(AppDbContext db, AccountingService accounting, AuditService audit)
    {
        _db = db; _accounting = accounting; _audit = audit;
    }

    // ---- Purchase Order ----
    public async Task<PurchaseOrder> CreatePoAsync(CreatePoRequest req, string? user)
    {
        if (req.Lines is null || req.Lines.Count == 0) throw new PurchasingException("PO has no lines.");
        var po = new PurchaseOrder
        {
            Number = await NextAsync("PO"),
            SupplierId = req.SupplierId, BranchId = req.BranchId, WarehouseId = req.WarehouseId,
            RequisitionId = req.RequisitionId, ExpectedDate = req.ExpectedDate, Notes = req.Notes,
            Status = PoStatus.Draft, CreatedBy = user,
        };
        foreach (var l in req.Lines)
        {
            var lineNet = l.Qty * l.UnitCost;
            var lineTax = decimal.Round(lineNet * l.TaxRatePct / 100m, 4);
            po.Lines.Add(new PurchaseOrderLine
            {
                PurchaseOrderId = po.Id, ItemId = l.ItemId, Qty = l.Qty, UnitCost = l.UnitCost,
                TaxRatePct = l.TaxRatePct, LineTotal = decimal.Round(lineNet + lineTax, 4), CreatedBy = user
            });
            po.SubTotal += lineNet;
            po.TaxTotal += lineTax;
        }
        po.GrandTotal = decimal.Round(po.SubTotal + po.TaxTotal, 4);
        _db.PurchaseOrders.Add(po);

        if (req.RequisitionId is Guid rid)
        {
            var reqn = await _db.PurchaseRequisitions.FirstOrDefaultAsync(r => r.Id == rid);
            if (reqn is not null) reqn.Status = ReqStatus.Converted;
        }
        _audit.Add(user, "PurchaseOrder.Create", nameof(PurchaseOrder), po.Id, $"{po.Number} total {po.GrandTotal}", po.BranchId);
        await _db.SaveChangesAsync();
        return po;
    }

    public async Task ApprovePoAsync(Guid id, string? user)
    {
        var po = await _db.PurchaseOrders.FirstOrDefaultAsync(p => p.Id == id)
            ?? throw new PurchasingException("PO not found.");
        if (po.Status != PoStatus.Draft) throw new PurchasingException($"PO is {po.Status}, cannot approve.");
        po.Status = PoStatus.Approved;
        _audit.Add(user, "PurchaseOrder.Approve", nameof(PurchaseOrder), po.Id, $"{po.Number} approved", po.BranchId);
        await _db.SaveChangesAsync();
    }

    // ---- Goods Receipt ----
    public async Task<GoodsReceipt> PostGrnAsync(CreateGrnRequest req, string? user)
    {
        var po = await _db.PurchaseOrders.Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == req.PurchaseOrderId)
            ?? throw new PurchasingException("PO not found.");
        if (po.Status is not (PoStatus.Approved or PoStatus.PartiallyReceived))
            throw new PurchasingException($"PO must be Approved to receive (is {po.Status}).");
        if (req.Lines is null || req.Lines.Count == 0) throw new PurchasingException("GRN has no lines.");

        await using var tx = await _db.Database.BeginTransactionAsync();
        var asOf = DateTime.UtcNow;

        var grn = new GoodsReceipt
        {
            Number = await NextAsync("GRN"), PurchaseOrderId = po.Id, WarehouseId = req.WarehouseId,
            Status = GrnStatus.Posted, ReceiptDate = asOf, PostedAt = asOf, CreatedBy = user,
        };
        decimal value = 0;
        foreach (var l in req.Lines)
        {
            if (l.Qty <= 0) continue;
            var poLine = po.Lines.FirstOrDefault(x => x.Id == l.PurchaseOrderLineId)
                ?? throw new PurchasingException("PO line not found for a receipt line.");
            var remaining = poLine.Qty - poLine.ReceivedQty;
            if (l.Qty > remaining) throw new PurchasingException(
                $"Receiving {l.Qty} exceeds outstanding {remaining} on the PO line.");

            var unitCost = l.UnitCost > 0 ? l.UnitCost : poLine.UnitCost;
            grn.Lines.Add(new GrnLine
            {
                GoodsReceiptId = grn.Id, PurchaseOrderLineId = poLine.Id, ItemId = l.ItemId,
                Qty = l.Qty, UnitCost = unitCost, BatchNo = l.BatchNo, ExpiryDate = l.ExpiryDate, CreatedBy = user
            });
            poLine.ReceivedQty += l.Qty;
            value += l.Qty * unitCost;

            _db.StockMovements.Add(new StockMovement
            {
                ItemId = l.ItemId, WarehouseId = req.WarehouseId, Type = MovementType.GrnReceipt,
                Qty = l.Qty, UnitCost = unitCost, BatchNo = l.BatchNo, ExpiryDate = l.ExpiryDate,
                SourceDocType = nameof(GoodsReceipt), SourceDocId = grn.Id, BusinessDate = asOf, CreatedBy = user
            });

            // Purchase-price change recosts products (blueprint §3).
            var item = await _db.Items.FirstAsync(i => i.Id == l.ItemId);
            item.LatestCost = unitCost;
        }
        if (grn.Lines.Count == 0) throw new PurchasingException("GRN has no valid lines.");

        po.Status = po.Lines.All(x => x.ReceivedQty >= x.Qty) ? PoStatus.Received : PoStatus.PartiallyReceived;
        _db.GoodsReceipts.Add(grn);

        // Accounting §6: Dr Inventory / Cr GRNI.
        await _accounting.PostAsync($"GRN {grn.Number} vs {po.Number}", nameof(GoodsReceipt), grn.Id, po.BranchId,
            new List<Posting> { new(Coa.Inventory, value, 0), new(Coa.Grni, 0, value) }, user, asOf);
        _audit.Add(user, "GoodsReceipt.Post", nameof(GoodsReceipt), grn.Id, $"{grn.Number} value {value}", po.BranchId);

        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return grn;
    }

    // ---- Supplier Invoice (three-way match) ----
    public async Task<SupplierInvoice> PostInvoiceAsync(CreateInvoiceRequest req, string? user)
    {
        var po = await _db.PurchaseOrders.Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == req.PurchaseOrderId)
            ?? throw new PurchasingException("PO not found.");
        var grn = await _db.GoodsReceipts.Include(g => g.Lines)
            .FirstOrDefaultAsync(g => g.Id == req.GoodsReceiptId && g.PurchaseOrderId == po.Id)
            ?? throw new PurchasingException("GRN not found for this PO.");

        // Lines default to the received goods at PO cost; caller may override unit cost to simulate a rate change.
        var lines = req.Lines is { Count: > 0 }
            ? req.Lines
            : grn.Lines.Select(gl =>
              {
                  var poLine = po.Lines.First(p => p.Id == gl.PurchaseOrderLineId);
                  return new InvoiceLineRequest(gl.ItemId, gl.Qty, poLine.UnitCost, poLine.TaxRatePct);
              }).ToList();

        // Three-way match: invoice qty <= received, rate within tolerance vs PO (§11.2).
        var breaches = new List<string>();
        decimal invGoods = 0, poGoods = 0, tax = 0;
        foreach (var l in lines)
        {
            var poLine = po.Lines.FirstOrDefault(p => p.ItemId == l.ItemId)
                ?? throw new PurchasingException("Invoice item not on the PO.");
            var received = grn.Lines.Where(g => g.ItemId == l.ItemId).Sum(g => g.Qty);
            if (l.Qty > received)
                breaches.Add($"qty {l.Qty} > received {received}");
            if (poLine.UnitCost > 0)
            {
                var dev = Math.Abs(l.UnitCost - poLine.UnitCost) / poLine.UnitCost * 100m;
                if (dev > TolerancePct)
                    breaches.Add($"rate {l.UnitCost} vs PO {poLine.UnitCost} ({dev:F1}% > {TolerancePct}%)");
            }
            invGoods += l.Qty * l.UnitCost;
            poGoods += l.Qty * poLine.UnitCost;
            tax += decimal.Round(l.Qty * l.UnitCost * l.TaxRatePct / 100m, 4);
        }

        if (breaches.Count > 0 && !req.ApproveException)
            throw new PurchasingException("Three-way match failed: " + string.Join("; ", breaches)
                + ". Re-submit with an authorised exception to override.");

        await using var tx = await _db.Database.BeginTransactionAsync();
        var asOf = DateTime.UtcNow;

        var inv = new SupplierInvoice
        {
            Number = await NextAsync("PINV"), SupplierId = po.SupplierId, PurchaseOrderId = po.Id,
            GoodsReceiptId = grn.Id, Status = PurchaseInvoiceStatus.Posted, InvoiceDate = asOf,
            SubTotal = decimal.Round(invGoods, 4), TaxTotal = decimal.Round(tax, 4),
            GrandTotal = decimal.Round(invGoods + tax, 4),
            MatchException = breaches.Count > 0, MatchNote = string.Join("; ", breaches), CreatedBy = user,
        };
        foreach (var l in lines)
            inv.Lines.Add(new SupplierInvoiceLine
            {
                SupplierInvoiceId = inv.Id, ItemId = l.ItemId, Qty = l.Qty, UnitCost = l.UnitCost,
                TaxRatePct = l.TaxRatePct, LineTotal = decimal.Round(l.Qty * l.UnitCost * (1 + l.TaxRatePct / 100m), 4), CreatedBy = user
            });
        _db.SupplierInvoices.Add(inv);

        // Accounting §7: clear GRNI at PO cost, post input tax, variance, raise AP.
        var diff = decimal.Round(invGoods - poGoods, 4);
        var postings = new List<Posting>
        {
            new(Coa.Grni, decimal.Round(poGoods, 4), 0),
            new(Coa.InputTax, decimal.Round(tax, 4), 0),
            new(Coa.AccountsPayable, 0, decimal.Round(invGoods + tax, 4)),
        };
        if (diff > 0) postings.Add(new Posting(Coa.PriceVariance, diff, 0));
        else if (diff < 0) postings.Add(new Posting(Coa.PriceVariance, 0, -diff));

        await _accounting.PostAsync($"Invoice {inv.Number} vs {po.Number}", nameof(SupplierInvoice), inv.Id, po.BranchId, postings, user, asOf);
        _audit.Add(user, inv.MatchException ? "SupplierInvoice.PostException" : "SupplierInvoice.Post",
            nameof(SupplierInvoice), inv.Id, $"{inv.Number} total {inv.GrandTotal}" + (inv.MatchException ? $" EXCEPTION: {inv.MatchNote}" : ""), po.BranchId);

        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return inv;
    }

    // ---- Payment ----
    public async Task<SupplierPayment> PayAsync(PayRequest req, string? user)
    {
        if (req.Amount <= 0) throw new PurchasingException("Payment amount must be > 0.");
        await using var tx = await _db.Database.BeginTransactionAsync();
        var asOf = DateTime.UtcNow;

        var pay = new SupplierPayment
        {
            Number = await NextAsync("PPAY"), SupplierId = req.SupplierId, SupplierInvoiceId = req.InvoiceId,
            Amount = req.Amount, Method = req.Method, PayDate = asOf, CreatedBy = user,
        };
        _db.SupplierPayments.Add(pay);

        // Accounting §8: Dr AP / Cr Cash|Bank.
        var cashAcc = req.Method == PaymentMethod.Bank ? Coa.Bank : Coa.Cash;
        await _accounting.PostAsync($"Supplier payment {pay.Number}", nameof(SupplierPayment), pay.Id, null,
            new List<Posting> { new(Coa.AccountsPayable, req.Amount, 0), new(cashAcc, 0, req.Amount) }, user, asOf);
        _audit.Add(user, "SupplierPayment.Post", nameof(SupplierPayment), pay.Id, $"{pay.Number} amount {pay.Amount} via {pay.Method}");

        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return pay;
    }

    private async Task<string> NextAsync(string prefix)
    {
        var day = DateTime.UtcNow.ToString("yyyyMMdd");
        var like = $"{prefix}-{day}-";
        var count = prefix switch
        {
            "PO" => await _db.PurchaseOrders.CountAsync(x => x.Number.StartsWith(like)),
            "GRN" => await _db.GoodsReceipts.CountAsync(x => x.Number.StartsWith(like)),
            "PINV" => await _db.SupplierInvoices.CountAsync(x => x.Number.StartsWith(like)),
            "PPAY" => await _db.SupplierPayments.CountAsync(x => x.Number.StartsWith(like)),
            _ => await _db.PurchaseRequisitions.CountAsync(x => x.Number.StartsWith(like)),
        };
        return $"{like}{count + 1:D4}";
    }
}
