using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Data;
using Ovrix.Api.Domain;
using Ovrix.Api.Dtos;
using Ovrix.Api.Services;

namespace Ovrix.Api.Controllers;

[ApiController]
[Route("api/sales")]
[Authorize]
public class SalesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly SalePostingService _posting;
    public SalesController(AppDbContext db, SalePostingService posting) { _db = db; _posting = posting; }

    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("shifts/open")]
    public async Task<IActionResult> OpenShift([FromQuery] Guid branchId)
    {
        var shift = await _db.CashShifts
            .Where(s => s.BranchId == branchId && s.CashierUserId == UserId && s.Status == ShiftStatus.Open)
            .OrderByDescending(s => s.OpenedAt).FirstOrDefaultAsync();
        return shift is null ? Ok(null) : Ok(Shift(shift));
    }

    [HttpPost("shifts/open")]
    public async Task<IActionResult> OpenShift(OpenShiftRequest r)
    {
        var existing = await _db.CashShifts.AnyAsync(s =>
            s.BranchId == r.BranchId && s.CashierUserId == UserId && s.Status == ShiftStatus.Open);
        if (existing) return Conflict(new { message = "An open shift already exists for this cashier." });

        var shift = new CashShift
        {
            BranchId = r.BranchId, CashierUserId = UserId, OpeningFloat = r.OpeningFloat,
            ExpectedCash = r.OpeningFloat, CreatedBy = User.Identity?.Name
        };
        _db.CashShifts.Add(shift);
        await _db.SaveChangesAsync();
        return Ok(Shift(shift));
    }

    /// <summary>Blind close: cashier declares physical cash, system computes difference (blueprint 14.1).</summary>
    [HttpPost("shifts/{id}/close")]
    public async Task<IActionResult> CloseShift(Guid id, CloseShiftRequest r)
    {
        var shift = await _db.CashShifts.FirstOrDefaultAsync(s => s.Id == id && s.Status == ShiftStatus.Open);
        if (shift is null) return NotFound(new { message = "Open shift not found." });
        shift.DeclaredCash = r.DeclaredCash;
        shift.ExpectedCash ??= shift.OpeningFloat;
        shift.Difference = r.DeclaredCash - shift.ExpectedCash;
        shift.Status = ShiftStatus.Closed;
        shift.ClosedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return Ok(Shift(shift));
    }

    [HttpPost]
    public async Task<IActionResult> Post(PostSaleRequest req)
    {
        try
        {
            var order = await _posting.PostAsync(req, User.Identity?.Name);
            return Ok(new { order.Id, order.Number, order.GrandTotal, order.CostTotal, order.GrossProfit });
        }
        catch (SaleException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid? branchId) =>
        Ok(await _db.SaleOrders
            .Where(s => branchId == null || s.BranchId == branchId)
            .OrderByDescending(s => s.PostedAt)
            .Take(100)
            .Select(s => new { s.Id, s.Number, Channel = s.Channel.ToString(), s.GrandTotal, s.CostTotal, s.GrossProfit, s.PostedAt })
            .ToListAsync());

    [HttpGet("{id}")]
    public async Task<IActionResult> Get(Guid id)
    {
        var s = await _db.SaleOrders.Include(x => x.Lines).ThenInclude(l => l.Item)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (s is null) return NotFound();
        return Ok(new
        {
            s.Id, s.Number, Channel = s.Channel.ToString(), s.SubTotal, s.DiscountTotal, s.TaxTotal,
            s.GrandTotal, s.CostTotal, s.GrossProfit, s.PostedAt,
            Lines = s.Lines.Select(l => new
            {
                Item = l.Item!.NameEn, l.Qty, l.UnitPrice, l.LineDiscount, l.TaxAmount,
                l.LineTotal, l.UnitCostSnapshot, l.LineCost, l.RecipeVersionSnapshot
            })
        });
    }

    private static object Shift(CashShift s) => new
    {
        s.Id, s.BranchId, s.OpeningFloat, Status = s.Status.ToString(),
        s.OpenedAt, s.ClosedAt, s.ExpectedCash, s.DeclaredCash, s.Difference
    };
}
