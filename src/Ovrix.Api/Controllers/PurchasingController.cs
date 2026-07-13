using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Data;
using Ovrix.Api.Domain;
using Ovrix.Api.Dtos;
using Ovrix.Api.Services;

namespace Ovrix.Api.Controllers;

[ApiController]
[Route("api/purchasing")]
[Authorize]
public class PurchasingController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly PurchasingService _svc;
    public PurchasingController(AppDbContext db, PurchasingService svc) { _db = db; _svc = svc; }

    private string? User_ => User.Identity?.Name;

    // ---- Suppliers ----
    [HttpGet("suppliers")]
    public async Task<IActionResult> Suppliers() =>
        Ok(await _db.Suppliers.Where(s => s.IsActive).OrderBy(s => s.Code)
            .Select(s => new { s.Id, s.Code, s.Name, s.Phone, s.PaymentTermsDays, s.TaxRatePct }).ToListAsync());

    [HttpPost("suppliers")]
    [Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> CreateSupplier(CreateSupplierRequest r)
    {
        if (await _db.Suppliers.AnyAsync(s => s.Code == r.Code))
            return Conflict(new { message = $"Supplier code {r.Code} exists." });
        var s = new Supplier { Code = r.Code, Name = r.Name, Phone = r.Phone, PaymentTermsDays = r.PaymentTermsDays, TaxRatePct = r.TaxRatePct, CreatedBy = User_ };
        _db.Suppliers.Add(s);
        await _db.SaveChangesAsync();
        return Ok(new { s.Id });
    }

    /// <summary>Supplier AP balance = posted invoices − payments (blueprint §11.3 outstanding).</summary>
    [HttpGet("suppliers/{id}/ledger")]
    public async Task<IActionResult> SupplierLedger(Guid id)
    {
        var invoiced = await _db.SupplierInvoices.Where(i => i.SupplierId == id && i.Status == PurchaseInvoiceStatus.Posted).SumAsync(i => (decimal?)i.GrandTotal) ?? 0;
        var paid = await _db.SupplierPayments.Where(p => p.SupplierId == id).SumAsync(p => (decimal?)p.Amount) ?? 0;
        return Ok(new { invoiced, paid, outstanding = invoiced - paid });
    }

    // ---- Requisition ----
    [HttpPost("requisitions")]
    public async Task<IActionResult> CreateReq(CreateRequisitionRequest r)
    {
        var day = DateTime.UtcNow.ToString("yyyyMMdd");
        var n = await _db.PurchaseRequisitions.CountAsync(x => x.Number.StartsWith($"PR-{day}-"));
        var req = new PurchaseRequisition
        {
            Number = $"PR-{day}-{n + 1:D4}", BranchId = r.BranchId, RequiredDate = r.RequiredDate,
            Notes = r.Notes, Status = ReqStatus.Approved, CreatedBy = User_
        };
        foreach (var l in r.Lines) req.Lines.Add(new PurchaseRequisitionLine { PurchaseRequisitionId = req.Id, ItemId = l.ItemId, Qty = l.Qty });
        _db.PurchaseRequisitions.Add(req);
        await _db.SaveChangesAsync();
        return Ok(new { req.Id, req.Number });
    }

    // ---- Purchase Orders ----
    [HttpGet("orders")]
    public async Task<IActionResult> Orders() =>
        Ok(await _db.PurchaseOrders.Include(p => p.Supplier).OrderByDescending(p => p.OrderDate).Take(100)
            .Select(p => new { p.Id, p.Number, Supplier = p.Supplier!.Name, Status = p.Status.ToString(), p.GrandTotal, p.OrderDate })
            .ToListAsync());

    [HttpGet("orders/{id}")]
    public async Task<IActionResult> Order(Guid id)
    {
        var p = await _db.PurchaseOrders.Include(x => x.Supplier).Include(x => x.Lines).ThenInclude(l => l.Item)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (p is null) return NotFound();
        return Ok(new
        {
            p.Id, p.Number, Supplier = p.Supplier!.Name, p.SupplierId, Status = p.Status.ToString(),
            p.WarehouseId, p.SubTotal, p.TaxTotal, p.GrandTotal, p.OrderDate,
            Lines = p.Lines.Select(l => new { l.Id, l.ItemId, Item = l.Item!.NameEn, l.Qty, l.UnitCost, l.TaxRatePct, l.ReceivedQty, l.LineTotal })
        });
    }

    [HttpGet("orders/{id}/receipts")]
    public async Task<IActionResult> Receipts(Guid id) =>
        Ok(await _db.GoodsReceipts.Where(g => g.PurchaseOrderId == id).OrderBy(g => g.ReceiptDate)
            .Select(g => new { g.Id, g.Number, Status = g.Status.ToString(), g.ReceiptDate }).ToListAsync());

    [HttpPost("orders")]
    [Authorize(Roles = "Admin,Manager")]
    public Task<IActionResult> CreatePo(CreatePoRequest r) => Guard(async () =>
    {
        var po = await _svc.CreatePoAsync(r, User_);
        return Ok(new { po.Id, po.Number, po.GrandTotal });
    });

    [HttpPost("orders/{id}/approve")]
    [Authorize(Roles = "Admin,Manager")]
    public Task<IActionResult> ApprovePo(Guid id) => Guard(async () => { await _svc.ApprovePoAsync(id, User_); return Ok(new { message = "PO approved." }); });

    // ---- Goods Receipt ----
    [HttpPost("grn")]
    [Authorize(Roles = "Admin,Manager,StoreKeeper")]
    public Task<IActionResult> PostGrn(CreateGrnRequest r) => Guard(async () =>
    {
        var grn = await _svc.PostGrnAsync(r, User_);
        return Ok(new { grn.Id, grn.Number });
    });

    // ---- Supplier Invoice (three-way match) ----
    [HttpPost("invoices")]
    [Authorize(Roles = "Admin,Manager")]
    public Task<IActionResult> PostInvoice(CreateInvoiceRequest r) => Guard(async () =>
    {
        var inv = await _svc.PostInvoiceAsync(r, User_);
        return Ok(new { inv.Id, inv.Number, inv.GrandTotal, inv.MatchException, inv.MatchNote });
    });

    // ---- Payment ----
    [HttpPost("payments")]
    [Authorize(Roles = "Admin,Manager")]
    public Task<IActionResult> Pay(PayRequest r) => Guard(async () =>
    {
        var pay = await _svc.PayAsync(r, User_);
        return Ok(new { pay.Id, pay.Number, pay.Amount });
    });

    private static async Task<IActionResult> Guard(Func<Task<IActionResult>> action)
    {
        try { return await action(); }
        catch (PurchasingException ex) { return new BadRequestObjectResult(new { message = ex.Message }); }
        catch (AccountingException ex) { return new BadRequestObjectResult(new { message = ex.Message }); }
    }
}
