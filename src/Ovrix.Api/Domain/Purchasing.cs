namespace Ovrix.Api.Domain;

public enum ReqStatus { Draft, Approved, Converted, Cancelled }
public enum PoStatus { Draft, Approved, PartiallyReceived, Received, Cancelled }
public enum GrnStatus { Draft, Posted }
public enum PurchaseInvoiceStatus { Draft, Posted }
public enum PaymentMethod { Cash, Bank }

// Blueprint §11.1 controlled chain: Requisition -> PO -> GRN -> Supplier Invoice -> Payment.

public class Supplier : Entity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public int PaymentTermsDays { get; set; }
    public decimal TaxRatePct { get; set; }
    public bool IsActive { get; set; } = true;
}

public class PurchaseRequisition : Entity
{
    public string Number { get; set; } = "";
    public Guid BranchId { get; set; }
    public ReqStatus Status { get; set; } = ReqStatus.Draft;
    public DateTime RequiredDate { get; set; } = DateTime.UtcNow;
    public string Notes { get; set; } = "";
    public List<PurchaseRequisitionLine> Lines { get; set; } = new();
}

public class PurchaseRequisitionLine : Entity
{
    public Guid PurchaseRequisitionId { get; set; }
    public Guid ItemId { get; set; }
    public decimal Qty { get; set; }
}

public class PurchaseOrder : Entity
{
    public string Number { get; set; } = "";
    public Guid SupplierId { get; set; }
    public Supplier? Supplier { get; set; }
    public Guid BranchId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid? RequisitionId { get; set; }
    public PoStatus Status { get; set; } = PoStatus.Draft;
    public DateTime OrderDate { get; set; } = DateTime.UtcNow;
    public DateTime? ExpectedDate { get; set; }
    public string Notes { get; set; } = "";
    public decimal SubTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public List<PurchaseOrderLine> Lines { get; set; } = new();
}

public class PurchaseOrderLine : Entity
{
    public Guid PurchaseOrderId { get; set; }
    public Guid ItemId { get; set; }
    public Item? Item { get; set; }
    public decimal Qty { get; set; }
    public decimal UnitCost { get; set; }
    public decimal TaxRatePct { get; set; }
    public decimal ReceivedQty { get; set; }
    public decimal LineTotal { get; set; }
}

public class GoodsReceipt : Entity
{
    public string Number { get; set; } = "";
    public Guid PurchaseOrderId { get; set; }
    public Guid WarehouseId { get; set; }
    public GrnStatus Status { get; set; } = GrnStatus.Draft;
    public DateTime ReceiptDate { get; set; } = DateTime.UtcNow;
    public DateTime? PostedAt { get; set; }
    public List<GrnLine> Lines { get; set; } = new();
}

public class GrnLine : Entity
{
    public Guid GoodsReceiptId { get; set; }
    public Guid PurchaseOrderLineId { get; set; }
    public Guid ItemId { get; set; }
    public decimal Qty { get; set; }
    public decimal UnitCost { get; set; }
    // Batch / expiry captured at receipt (blueprint §10.2). FEFO consumption is a later phase.
    public string? BatchNo { get; set; }
    public DateTime? ExpiryDate { get; set; }
}

public class SupplierInvoice : Entity
{
    public string Number { get; set; } = "";
    public Guid SupplierId { get; set; }
    public Supplier? Supplier { get; set; }
    public Guid PurchaseOrderId { get; set; }
    public Guid GoodsReceiptId { get; set; }
    public PurchaseInvoiceStatus Status { get; set; } = PurchaseInvoiceStatus.Draft;
    public DateTime InvoiceDate { get; set; } = DateTime.UtcNow;
    public decimal SubTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal GrandTotal { get; set; }
    /// <summary>True when a three-way-match tolerance breach was authorised (§11.2).</summary>
    public bool MatchException { get; set; }
    public string MatchNote { get; set; } = "";
    public List<SupplierInvoiceLine> Lines { get; set; } = new();
}

public class SupplierInvoiceLine : Entity
{
    public Guid SupplierInvoiceId { get; set; }
    public Guid ItemId { get; set; }
    public decimal Qty { get; set; }
    public decimal UnitCost { get; set; }
    public decimal TaxRatePct { get; set; }
    public decimal LineTotal { get; set; }
}

public class SupplierPayment : Entity
{
    public string Number { get; set; } = "";
    public Guid SupplierId { get; set; }
    public Guid? SupplierInvoiceId { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public DateTime PayDate { get; set; } = DateTime.UtcNow;
}
