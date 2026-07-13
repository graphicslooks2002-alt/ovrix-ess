using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Data;

namespace Ovrix.Api.Controllers;

[ApiController]
[Route("api/audit")]
[Authorize(Roles = "Admin,Manager")]
public class AuditController : ControllerBase
{
    private readonly AppDbContext _db;
    public AuditController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? action, [FromQuery] int take = 200) =>
        Ok(await _db.AuditLogs
            .Where(a => action == null || a.Action == action)
            .OrderByDescending(a => a.At).Take(Math.Clamp(take, 1, 1000))
            .Select(a => new { a.Id, a.At, a.User, a.Action, a.EntityType, a.EntityId, a.Summary })
            .ToListAsync());
}
