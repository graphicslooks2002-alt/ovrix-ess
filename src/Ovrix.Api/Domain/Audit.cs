namespace Ovrix.Api.Domain;

/// <summary>
/// Immutable audit record (blueprint §17.3, acceptance criterion #8). Append-only:
/// every sensitive action (login, post, approve, cancel, refund, discount, adjustment) writes one row.
/// </summary>
public class AuditLog : Entity
{
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string User { get; set; } = "";
    public string Action { get; set; } = "";        // e.g. "Sale.Post", "PurchaseOrder.Approve"
    public string EntityType { get; set; } = "";
    public Guid? EntityId { get; set; }
    public string Summary { get; set; } = "";
    public Guid? BranchId { get; set; }
}
