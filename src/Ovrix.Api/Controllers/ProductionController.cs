using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Data;
using Ovrix.Api.Dtos;
using Ovrix.Api.Services;

namespace Ovrix.Api.Controllers;

[ApiController]
[Route("api/production")]
[Authorize]
public class ProductionController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ProductionService _svc;
    public ProductionController(AppDbContext db, ProductionService svc) { _db = db; _svc = svc; }

    [HttpGet("orders")]
    public async Task<IActionResult> Orders() =>
        Ok(await _db.ProductionOrders.Include(o => o.Item).OrderByDescending(o => o.PlannedDate).Take(100)
            .Select(o => new
            {
                o.Id, o.Number, Item = o.Item!.NameEn, Status = o.Status.ToString(),
                o.PlannedQty, o.ActualOutputQty, o.ActualWastageQty, o.YieldPct,
                o.StandardUnitCost, o.ActualUnitCost, o.CostVariance, o.WipCost,
                o.RecipeVersion, o.BatchNo, o.ExpiryDate, Quality = o.Quality.ToString(), o.PlannedDate
            }).ToListAsync());

    [HttpPost("orders")]
    [Authorize(Roles = "Admin,Manager")]
    public Task<IActionResult> Create(CreateProductionRequest r) => Guard(async () =>
    {
        var o = await _svc.CreateAsync(r, User.Identity?.Name);
        return Ok(new { o.Id, o.Number, o.StandardUnitCost, o.RecipeVersion });
    });

    /// <summary>Issue the recipe's materials (FEFO) into WIP.</summary>
    [HttpPost("orders/{id}/release")]
    [Authorize(Roles = "Admin,Manager")]
    public Task<IActionResult> Release(Guid id) => Guard(async () =>
    {
        var o = await _svc.ReleaseAsync(id, User.Identity?.Name);
        return Ok(new { o.Id, o.Number, o.WipCost, Status = o.Status.ToString() });
    });

    /// <summary>Record actual output/wastage/quality and receive the batch at actual cost.</summary>
    [HttpPost("orders/{id}/complete")]
    [Authorize(Roles = "Admin,Manager")]
    public Task<IActionResult> Complete(Guid id, CompleteProductionRequest r) => Guard(async () =>
    {
        var o = await _svc.CompleteAsync(id, r, User.Identity?.Name);
        return Ok(new { o.Id, o.Number, o.ActualOutputQty, o.YieldPct, o.ActualUnitCost, o.StandardUnitCost, o.CostVariance, o.BatchNo });
    });

    private static async Task<IActionResult> Guard(Func<Task<IActionResult>> action)
    {
        try { return await action(); }
        catch (ProductionException ex) { return new BadRequestObjectResult(new { message = ex.Message }); }
        catch (AccountingException ex) { return new BadRequestObjectResult(new { message = ex.Message }); }
    }
}
