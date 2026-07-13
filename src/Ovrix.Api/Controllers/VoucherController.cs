using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Data;
using Ovrix.Api.Dtos;
using Ovrix.Api.Services;

namespace Ovrix.Api.Controllers;

[ApiController]
[Route("api/vouchers")]
[Authorize]
public class VoucherController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly VoucherService _svc;
    public VoucherController(AppDbContext db, VoucherService svc) { _db = db; _svc = svc; }

    [HttpGet]
    public async Task<IActionResult> List() =>
        Ok(await _db.Vouchers.OrderByDescending(v => v.Date).Take(100)
            .Select(v => new { v.Id, v.Number, Type = v.Type.ToString(), v.Date, v.Amount, v.DebitAccountCode, v.CreditAccountCode, v.Memo })
            .ToListAsync());

    [HttpPost]
    [Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> Create(CreateVoucherRequest req)
    {
        try
        {
            var v = await _svc.CreateAsync(req, User.Identity?.Name);
            return Ok(new { v.Id, v.Number, v.Amount });
        }
        catch (VoucherException ex) { return BadRequest(new { message = ex.Message }); }
        catch (AccountingException ex) { return BadRequest(new { message = ex.Message }); }
    }
}
