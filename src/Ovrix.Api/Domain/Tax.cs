namespace Ovrix.Api.Domain;

public enum TaxType { SalesTax, WithholdingTax, AdvanceTax }
public enum TaxDocType { Sale, Purchase }

/// <summary>
/// Configurable, effective-dated tax rule (blueprint §13). Rates are never hard-coded:
/// the engine evaluates rules against the transaction context. Rules are versioned by
/// effective date — a change closes the old row and opens a new one, so historical
/// transactions keep the rule that applied at the time.
/// </summary>
public class TaxRule : Entity
{
    public string Name { get; set; } = "";
    public TaxType Type { get; set; }
    public TaxDocType DocType { get; set; }

    // Scope — null means "applies to any". More specific matches win (see TaxEngine).
    public string? ItemTaxGroup { get; set; }     // e.g. STANDARD, ZERO, EXEMPT
    public Guid? BranchId { get; set; }
    public string? Region { get; set; }
    public string? PartyCategory { get; set; }    // customer/supplier category

    public decimal Rate { get; set; }
    public bool IsInclusive { get; set; }
    /// <summary>Recoverable tax goes to an asset (input tax); non-recoverable loads into cost.</summary>
    public bool IsRecoverable { get; set; } = true;

    public DateTime EffectiveFrom { get; set; } = DateTime.UtcNow;
    public DateTime? EffectiveTo { get; set; }
    /// <summary>Tie-breaker when two rules match equally; higher wins.</summary>
    public int Priority { get; set; }
    public int Version { get; set; } = 1;
    public bool IsActive { get; set; } = true;
}
