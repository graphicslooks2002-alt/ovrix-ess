namespace Ovrix.Api.Domain;

public enum ProductionStatus { Planned, Released, Completed, Cancelled }
public enum QualityStatus { Pending, Released, Rejected }

/// <summary>
/// Central-kitchen production order (blueprint §12). Plan → issue materials into WIP →
/// record actual output/wastage → quality release → receive output at actual batch cost.
/// </summary>
public class ProductionOrder : Entity
{
    public string Number { get; set; } = "";
    public Guid ItemId { get; set; }               // output item (finished or semi-finished)
    public Item? Item { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid? BranchId { get; set; }
    public ProductionStatus Status { get; set; } = ProductionStatus.Planned;

    public decimal PlannedQty { get; set; }
    /// <summary>Recipe version used — output cost and material requirement are tied to it (§12.3).</summary>
    public int? RecipeVersion { get; set; }
    public decimal StandardUnitCost { get; set; }

    public DateTime PlannedDate { get; set; } = DateTime.UtcNow;
    public DateTime? ReleasedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    // Actuals captured at completion.
    public decimal ActualOutputQty { get; set; }
    public decimal ActualWastageQty { get; set; }
    public decimal LabourMinutes { get; set; }
    public string? Line { get; set; }
    public string? Shift { get; set; }
    public QualityStatus Quality { get; set; } = QualityStatus.Pending;
    public string? VarianceReason { get; set; }

    // Batch identity of the output (feeds FEFO).
    public string? BatchNo { get; set; }
    public DateTime? ManufactureDate { get; set; }
    public DateTime? ExpiryDate { get; set; }

    /// <summary>Total cost of materials issued into WIP.</summary>
    public decimal WipCost { get; set; }
    /// <summary>WipCost ÷ ActualOutputQty — the true cost of this batch (§7.6 actual batch cost).</summary>
    public decimal ActualUnitCost { get; set; }
    /// <summary>ActualOutputQty ÷ PlannedQty × 100.</summary>
    public decimal YieldPct { get; set; }
    /// <summary>(ActualUnitCost − StandardUnitCost) × ActualOutputQty (§12.4).</summary>
    public decimal CostVariance { get; set; }
}
