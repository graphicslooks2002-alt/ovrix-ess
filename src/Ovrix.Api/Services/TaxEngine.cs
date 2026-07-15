using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Data;
using Ovrix.Api.Domain;

namespace Ovrix.Api.Services;

/// <summary>Transaction context the tax engine evaluates rules against (blueprint §13.3).</summary>
public record TaxContext(
    TaxDocType DocType,
    string ItemTaxGroup,
    DateTime Date,
    Guid? BranchId = null,
    string? Region = null,
    string? PartyCategory = null,
    TaxType Type = TaxType.SalesTax);

/// <summary>Resolved tax for a context. RuleId is null when no rule matched (fallback used).</summary>
public record TaxResolution(decimal Rate, bool IsInclusive, bool IsRecoverable, Guid? RuleId, int? Version, string RuleName);

/// <summary>
/// Configurable tax engine (blueprint §13.1): rates live in data, not code. Picks the
/// effective-dated rule that matches the transaction context most specifically.
/// </summary>
public class TaxEngine
{
    private readonly AppDbContext _db;
    public TaxEngine(AppDbContext db) => _db = db;

    public async Task<TaxResolution?> ResolveAsync(TaxContext ctx)
    {
        var candidates = await _db.TaxRules
            .Where(r => r.IsActive
                        && r.Type == ctx.Type
                        && r.DocType == ctx.DocType
                        && r.EffectiveFrom <= ctx.Date
                        && (r.EffectiveTo == null || r.EffectiveTo >= ctx.Date)
                        && (r.ItemTaxGroup == null || r.ItemTaxGroup == ctx.ItemTaxGroup)
                        && (r.BranchId == null || r.BranchId == ctx.BranchId)
                        && (r.Region == null || r.Region == ctx.Region)
                        && (r.PartyCategory == null || r.PartyCategory == ctx.PartyCategory))
            .ToListAsync();

        if (candidates.Count == 0) return null;

        // Most specific wins: count the non-null scope fields; then priority; then newest effective date.
        var best = candidates
            .OrderByDescending(Specificity)
            .ThenByDescending(r => r.Priority)
            .ThenByDescending(r => r.EffectiveFrom)
            .ThenByDescending(r => r.Version)
            .First();

        return new TaxResolution(best.Rate, best.IsInclusive, best.IsRecoverable, best.Id, best.Version, best.Name);
    }

    /// <summary>Resolve for an item, falling back to the item's own rate when no rule matches.</summary>
    public async Task<TaxResolution> ResolveForItemAsync(Item item, TaxDocType docType, DateTime date, Guid? branchId = null, string? partyCategory = null)
    {
        var hit = await ResolveAsync(new TaxContext(docType, item.TaxGroup, date, branchId, PartyCategory: partyCategory));
        return hit ?? new TaxResolution(item.TaxRatePct, false, true, null, null, "item fallback rate");
    }

    private static int Specificity(TaxRule r) =>
        (r.ItemTaxGroup is null ? 0 : 1) + (r.BranchId is null ? 0 : 1)
        + (r.Region is null ? 0 : 1) + (r.PartyCategory is null ? 0 : 1);
}
