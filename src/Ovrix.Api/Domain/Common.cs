namespace Ovrix.Api.Domain;

/// <summary>Base for all persisted entities. Every record carries id + creation audit context.</summary>
public abstract class Entity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? CreatedBy { get; set; }
}

public enum UserRole { Admin, Manager, Cashier, StoreKeeper }

public enum ItemType { RawMaterial, SemiFinished, Finished, Packaging, Resale, Consumable, Service }

public enum RecipeStatus { Draft, Approved, Locked }

/// <summary>Signed, immutable stock ledger movement types (blueprint 10.1).</summary>
public enum MovementType
{
    OpeningStock,
    GrnReceipt,
    ProductionReceipt,
    TransferIn,
    CustomerReturn,
    ProductionIssue,
    SaleConsumption,
    TransferOut,
    Wastage,
    Adjustment
}

public enum SalesChannel { DineIn, Takeaway, Delivery, Online, Corporate }

public enum SaleStatus { Draft, Posted, Cancelled }

public enum ShiftStatus { Open, Closed }
