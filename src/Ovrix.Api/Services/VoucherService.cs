using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Data;
using Ovrix.Api.Domain;
using Ovrix.Api.Dtos;

namespace Ovrix.Api.Services;

public class VoucherException : Exception { public VoucherException(string m) : base(m) { } }

/// <summary>Cash/bank/journal vouchers (blueprint §14.2). Each posts one balanced journal.</summary>
public class VoucherService
{
    private readonly AppDbContext _db;
    private readonly AccountingService _accounting;
    private readonly AuditService _audit;

    public VoucherService(AppDbContext db, AccountingService accounting, AuditService audit)
    {
        _db = db; _accounting = accounting; _audit = audit;
    }

    public async Task<Voucher> CreateAsync(CreateVoucherRequest req, string? user)
    {
        if (req.Amount <= 0) throw new VoucherException("Amount must be > 0.");
        if (string.IsNullOrWhiteSpace(req.CounterAccountCode)) throw new VoucherException("Counter account required.");

        // Resolve the debit/credit legs from the voucher type.
        var (dr, cr) = req.Type switch
        {
            VoucherType.CashReceipt => (Coa.Cash, req.CounterAccountCode),
            VoucherType.CashPayment => (req.CounterAccountCode, Coa.Cash),
            VoucherType.BankReceipt => (Coa.Bank, req.CounterAccountCode),
            VoucherType.BankPayment => (req.CounterAccountCode, Coa.Bank),
            VoucherType.Journal => (req.CounterAccountCode,
                req.OtherAccountCode ?? throw new VoucherException("Journal voucher needs a second account.")),
            _ => throw new VoucherException("Unknown voucher type."),
        };
        if (dr == cr) throw new VoucherException("Debit and credit accounts must differ.");

        await using var tx = await _db.Database.BeginTransactionAsync();
        var asOf = DateTime.UtcNow;
        var v = new Voucher
        {
            Number = await NextAsync(asOf), Type = req.Type, Date = asOf, Memo = req.Memo,
            Amount = req.Amount, DebitAccountCode = dr, CreditAccountCode = cr, BranchId = req.BranchId, CreatedBy = user,
        };
        _db.Vouchers.Add(v);

        await _accounting.PostAsync($"{req.Type} {v.Number}: {req.Memo}", nameof(Voucher), v.Id, req.BranchId,
            new List<Posting> { new(dr, req.Amount, 0), new(cr, 0, req.Amount) }, user, asOf);
        _audit.Add(user, $"Voucher.{req.Type}", nameof(Voucher), v.Id, $"{v.Number} {req.Amount} Dr {dr}/Cr {cr} — {req.Memo}", req.BranchId);

        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return v;
    }

    private async Task<string> NextAsync(DateTime date)
    {
        var day = date.ToString("yyyyMMdd");
        var n = await _db.Vouchers.CountAsync(x => x.Number.StartsWith($"VCH-{day}-"));
        return $"VCH-{day}-{n + 1:D4}";
    }
}
