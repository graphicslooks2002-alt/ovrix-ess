namespace Ovrix.Api.Domain;

/// <summary>
/// Immutable stock ledger (blueprint 10.1). Balance is DERIVED from summed movements,
/// never stored as an editable field. Qty is signed: +in / -out.
/// </summary>
public class StockMovement : Entity
{
    public Guid ItemId { get; set; }
    public Item? Item { get; set; }
    public Guid WarehouseId { get; set; }
    public MovementType Type { get; set; }
    /// <summary>Signed quantity in the item stock UOM. Positive = receipt, negative = issue.</summary>
    public decimal Qty { get; set; }
    public decimal UnitCost { get; set; }
    public string SourceDocType { get; set; } = "";
    public Guid? SourceDocId { get; set; }
    public DateTime BusinessDate { get; set; } = DateTime.UtcNow;
    // Batch / expiry dimension for FEFO (blueprint §10.2). Null = untracked batch.
    public string? BatchNo { get; set; }
    public DateTime? ExpiryDate { get; set; }
}
