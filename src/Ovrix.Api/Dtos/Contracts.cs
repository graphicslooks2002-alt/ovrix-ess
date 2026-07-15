using Ovrix.Api.Domain;

namespace Ovrix.Api.Dtos;

public record LoginRequest(string Username, string Password);
public record LoginResponse(string Token, string Username, string FullName, string Role, Guid? BranchId);

public record OpenShiftRequest(Guid BranchId, decimal OpeningFloat);
public record CloseShiftRequest(decimal DeclaredCash);
public record ReverseRequest(string? Reason);

public record SaleLineRequest(Guid ItemId, decimal Qty, decimal? UnitPrice, decimal LineDiscount);
public record PostSaleRequest(
    Guid BranchId,
    Guid WarehouseId,
    Guid? CashShiftId,
    SalesChannel Channel,
    List<SaleLineRequest> Lines);

public record StockBalanceRow(Guid ItemId, string Sku, string NameEn, decimal Balance, string Uom);

public record CreateItemRequest(
    string Sku, string NameEn, string NameUr, ItemType Type, Guid StockUomId,
    decimal SellingPrice, decimal StandardCost, decimal LatestCost, decimal TaxRatePct, bool TrackStock);

public record RecipeLineRequest(Guid ComponentItemId, decimal Qty, decimal WastagePct);
public record CreateRecipeRequest(Guid ItemId, DateTime EffectiveFrom, List<RecipeLineRequest> Lines);

public record StockAdjustRequest(Guid ItemId, Guid WarehouseId, decimal Qty, MovementType Type, decimal UnitCost, string? BatchNo, DateTime? ExpiryDate);

// ---- Purchasing (blueprint §11) ----
public record CreateSupplierRequest(string Code, string Name, string Phone, int PaymentTermsDays, decimal TaxRatePct);

public record ReqLineRequest(Guid ItemId, decimal Qty);
public record CreateRequisitionRequest(Guid BranchId, DateTime RequiredDate, string Notes, List<ReqLineRequest> Lines);

public record PoLineRequest(Guid ItemId, decimal Qty, decimal UnitCost, decimal TaxRatePct);
public record CreatePoRequest(
    Guid SupplierId, Guid BranchId, Guid WarehouseId, Guid? RequisitionId,
    DateTime? ExpectedDate, string Notes, List<PoLineRequest> Lines);

public record GrnLineRequest(Guid PurchaseOrderLineId, Guid ItemId, decimal Qty, decimal UnitCost, string? BatchNo, DateTime? ExpiryDate);
public record CreateGrnRequest(Guid PurchaseOrderId, Guid WarehouseId, List<GrnLineRequest> Lines);

public record InvoiceLineRequest(Guid ItemId, decimal Qty, decimal UnitCost, decimal TaxRatePct);
public record CreateInvoiceRequest(Guid PurchaseOrderId, Guid GoodsReceiptId, bool ApproveException, List<InvoiceLineRequest>? Lines);

public record PayRequest(Guid SupplierId, Guid? InvoiceId, decimal Amount, PaymentMethod Method);

// ---- Production / central kitchen (blueprint §12) ----
public record CreateProductionRequest(Guid ItemId, Guid WarehouseId, Guid? BranchId, decimal PlannedQty, DateTime? PlannedDate);
public record CompleteProductionRequest(
    decimal ActualOutputQty, decimal ActualWastageQty, decimal LabourMinutes,
    string? Line, string? Shift, QualityStatus Quality, string? VarianceReason,
    string? BatchNo, DateTime? ExpiryDate);

// ---- Tax engine (blueprint §13) ----
public record CreateTaxRuleRequest(
    string Name, TaxType Type, TaxDocType DocType,
    string? ItemTaxGroup, Guid? BranchId, string? Region, string? PartyCategory,
    decimal Rate, bool IsInclusive, bool IsRecoverable, DateTime EffectiveFrom, int Priority);

// ---- Vouchers (blueprint §14.2) ----
public record CreateVoucherRequest(VoucherType Type, decimal Amount, string CounterAccountCode, string? OtherAccountCode, string Memo, Guid? BranchId);
