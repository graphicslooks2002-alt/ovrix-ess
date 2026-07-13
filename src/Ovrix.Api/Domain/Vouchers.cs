namespace Ovrix.Api.Domain;

/// <summary>Cash/bank/journal voucher types (blueprint §14.2).</summary>
public enum VoucherType { CashReceipt, CashPayment, BankReceipt, BankPayment, Journal }

/// <summary>
/// A cash/bank/journal voucher. Posts one balanced journal (Dr/Cr the resolved accounts) for the amount.
/// CR/CP/BR/BP fix the cash or bank leg by type; Journal takes both accounts explicitly.
/// </summary>
public class Voucher : Entity
{
    public string Number { get; set; } = "";
    public VoucherType Type { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow;
    public string Memo { get; set; } = "";
    public decimal Amount { get; set; }
    public string DebitAccountCode { get; set; } = "";
    public string CreditAccountCode { get; set; } = "";
    public Guid? BranchId { get; set; }
}
