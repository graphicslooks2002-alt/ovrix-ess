namespace Ovrix.Api.Domain;

/// <summary>Cashier shift with open/close + blind declaration (blueprint 14.1).</summary>
public class CashShift : Entity
{
    public Guid BranchId { get; set; }
    public Guid CashierUserId { get; set; }
    public decimal OpeningFloat { get; set; }
    public ShiftStatus Status { get; set; } = ShiftStatus.Open;
    public DateTime OpenedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ClosedAt { get; set; }
    public decimal? DeclaredCash { get; set; }
    public decimal? ExpectedCash { get; set; }
    public decimal? Difference { get; set; }
}

public class SaleOrder : Entity
{
    public string Number { get; set; } = "";
    public Guid BranchId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid? CashShiftId { get; set; }
    public SalesChannel Channel { get; set; }
    public SaleStatus Status { get; set; } = SaleStatus.Draft;
    public DateTime BusinessDate { get; set; } = DateTime.UtcNow;
    public DateTime? PostedAt { get; set; }

    public decimal SubTotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal GrandTotal { get; set; }
    // Sale-time snapshot fields (blueprint 7.7) — never rewritten by later cost changes.
    public decimal CostTotal { get; set; }
    public decimal GrossProfit { get; set; }

    public List<SaleLine> Lines { get; set; } = new();
}

public class SaleLine : Entity
{
    public Guid SaleOrderId { get; set; }
    public Guid ItemId { get; set; }
    public Item? Item { get; set; }
    public decimal Qty { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineDiscount { get; set; }
    public decimal TaxRatePct { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
    /// <summary>Tax rule that applied at sale time — historical transactions keep their rule version (§13).</summary>
    public Guid? TaxRuleId { get; set; }
    public int? TaxRuleVersion { get; set; }
    // Permanent cost snapshot (blueprint 7.7).
    public decimal UnitCostSnapshot { get; set; }
    public decimal LineCost { get; set; }
    public int? RecipeVersionSnapshot { get; set; }
}
