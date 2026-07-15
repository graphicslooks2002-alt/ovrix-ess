using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Data;
using Ovrix.Api.Domain;
using Ovrix.Api.Dtos;
using Ovrix.Api.Services;

namespace Ovrix.Api.Controllers;

[ApiController]
[Route("api/tax")]
[Authorize]
public class TaxController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly TaxEngine _engine;
    private readonly AuditService _audit;
    public TaxController(AppDbContext db, TaxEngine engine, AuditService audit) { _db = db; _engine = engine; _audit = audit; }

    [HttpGet("rules")]
    public async Task<IActionResult> Rules() =>
        Ok(await _db.TaxRules.OrderBy(r => r.DocType).ThenBy(r => r.ItemTaxGroup).ThenByDescending(r => r.EffectiveFrom)
            .Select(r => new
            {
                r.Id, r.Name, Type = r.Type.ToString(), DocType = r.DocType.ToString(),
                r.ItemTaxGroup, r.Region, r.PartyCategory, r.Rate, r.IsInclusive, r.IsRecoverable,
                r.EffectiveFrom, r.EffectiveTo, r.Priority, r.Version, r.IsActive
            }).ToListAsync());

    /// <summary>
    /// Add a rule version. Any open rule with the same scope is closed at the new effective date,
    /// so historical transactions keep the rule that applied then (blueprint §13, UAT-TAX-01).
    /// </summary>
    [HttpPost("rules")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(CreateTaxRuleRequest r)
    {
        if (r.Rate < 0) return BadRequest(new { message = "Rate cannot be negative." });

        var sameScope = await _db.TaxRules
            .Where(x => x.IsActive && x.Type == r.Type && x.DocType == r.DocType
                        && x.ItemTaxGroup == r.ItemTaxGroup && x.BranchId == r.BranchId
                        && x.Region == r.Region && x.PartyCategory == r.PartyCategory
                        && x.EffectiveTo == null)
            .OrderByDescending(x => x.Version).ToListAsync();

        foreach (var prev in sameScope.Where(p => p.EffectiveFrom < r.EffectiveFrom))
            prev.EffectiveTo = r.EffectiveFrom.AddSeconds(-1);   // close the old version

        var rule = new TaxRule
        {
            Name = r.Name, Type = r.Type, DocType = r.DocType,
            ItemTaxGroup = r.ItemTaxGroup, BranchId = r.BranchId, Region = r.Region, PartyCategory = r.PartyCategory,
            Rate = r.Rate, IsInclusive = r.IsInclusive, IsRecoverable = r.IsRecoverable,
            EffectiveFrom = r.EffectiveFrom, Priority = r.Priority,
            Version = (sameScope.FirstOrDefault()?.Version ?? 0) + 1,
            CreatedBy = User.Identity?.Name,
        };
        _db.TaxRules.Add(rule);
        _audit.Add(User.Identity?.Name, "Tax.RuleCreate", nameof(TaxRule), rule.Id,
            $"{rule.Name} v{rule.Version} {rule.Rate}% {rule.DocType}/{rule.ItemTaxGroup ?? "any"} from {rule.EffectiveFrom:yyyy-MM-dd}");
        await _db.SaveChangesAsync();
        return Ok(new { rule.Id, rule.Version });
    }

    /// <summary>Preview which rule the engine picks for a context — no side effects.</summary>
    [HttpGet("resolve")]
    public async Task<IActionResult> Resolve(
        [FromQuery] string taxGroup = "STANDARD",
        [FromQuery] TaxDocType docType = TaxDocType.Sale,
        [FromQuery] DateTime? date = null,
        [FromQuery] Guid? branchId = null)
    {
        var hit = await _engine.ResolveAsync(new TaxContext(docType, taxGroup, date ?? DateTime.UtcNow, branchId));
        if (hit is null) return Ok(new { matched = false });
        return Ok(new { matched = true, hit.Rate, hit.IsInclusive, hit.IsRecoverable, hit.RuleId, hit.Version, hit.RuleName });
    }
}
