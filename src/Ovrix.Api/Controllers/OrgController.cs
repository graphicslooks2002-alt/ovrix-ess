using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Data;

namespace Ovrix.Api.Controllers;

[ApiController]
[Route("api/org")]
[Authorize]
public class OrgController : ControllerBase
{
    private readonly AppDbContext _db;
    public OrgController(AppDbContext db) => _db = db;

    [HttpGet("branches")]
    public async Task<IActionResult> Branches() =>
        Ok(await _db.Branches.Select(b => new { b.Id, b.Code, b.Name }).ToListAsync());

    [HttpGet("warehouses")]
    public async Task<IActionResult> Warehouses([FromQuery] Guid? branchId) =>
        Ok(await _db.Warehouses
            .Where(w => branchId == null || w.BranchId == branchId)
            .Select(w => new { w.Id, w.Code, w.Name, w.BranchId, w.AllowNegativeStock })
            .ToListAsync());
}
