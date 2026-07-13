using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Data;
using Ovrix.Api.Domain;

namespace Ovrix.Api.Services;

public class AccountingException : Exception { public AccountingException(string m) : base(m) { } }

/// <summary>Journal line as (account code, debit, credit).</summary>
public readonly record struct Posting(string Code, decimal Debit, decimal Credit);

/// <summary>
/// Double-entry posting engine (blueprint 15). Builds balanced, immutable journals from the
/// posting matrix. Adds entities to the context WITHOUT saving, so callers can post a business
/// document and its journal in one atomic transaction (transactional-outbox spirit, 4.4).
/// </summary>
public class AccountingService
{
    private readonly AppDbContext _db;
    public AccountingService(AppDbContext db) => _db = db;

    /// <summary>Post a balanced journal. Throws if debits != credits. Does not call SaveChanges.</summary>
    public async Task<JournalEntry> PostAsync(
        string memo, string docType, Guid? docId, Guid? branchId,
        IReadOnlyList<Posting> postings, string? user, DateTime? date = null)
    {
        var lines = postings.Where(p => p.Debit != 0 || p.Credit != 0).ToList();
        if (lines.Count == 0) throw new AccountingException("Journal has no lines.");

        var debit = lines.Sum(l => l.Debit);
        var credit = lines.Sum(l => l.Credit);
        if (decimal.Round(debit, 4) != decimal.Round(credit, 4))
            throw new AccountingException($"Unbalanced journal: debit {debit} != credit {credit}.");

        var accounts = await _db.Accounts.ToDictionaryAsync(a => a.Code);
        var when = date ?? DateTime.UtcNow;

        var entry = new JournalEntry
        {
            Number = await NextNumberAsync(when),
            EntryDate = when,
            Memo = memo,
            DocumentType = docType,
            DocumentId = docId,
            BranchId = branchId,
            CreatedBy = user,
        };
        foreach (var p in lines)
        {
            if (!accounts.TryGetValue(p.Code, out var acc))
                throw new AccountingException($"Account {p.Code} not in Chart of Accounts.");
            entry.Lines.Add(new JournalLine
            {
                JournalEntryId = entry.Id, AccountId = acc.Id, Debit = p.Debit, Credit = p.Credit, CreatedBy = user
            });
        }
        _db.JournalEntries.Add(entry);
        return entry;
    }

    /// <summary>
    /// Post a reversing entry for a document's journal (blueprint §15.4: correct via reversal, never edit).
    /// Swaps debit/credit of the original lines and links back via ReversesEntryId. Does not SaveChanges.
    /// </summary>
    public async Task<JournalEntry?> ReverseDocumentAsync(string docType, Guid docId, string memo, string? user, DateTime? date = null)
    {
        var original = await _db.JournalEntries.Include(j => j.Lines)
            .FirstOrDefaultAsync(j => j.DocumentType == docType && j.DocumentId == docId && j.ReversesEntryId == null);
        if (original is null) return null;

        var when = date ?? DateTime.UtcNow;
        var rev = new JournalEntry
        {
            Number = await NextNumberAsync(when), EntryDate = when, Memo = memo,
            DocumentType = docType, DocumentId = docId, BranchId = original.BranchId,
            ReversesEntryId = original.Id, CreatedBy = user,
        };
        foreach (var l in original.Lines)
            rev.Lines.Add(new JournalLine { JournalEntryId = rev.Id, AccountId = l.AccountId, Debit = l.Credit, Credit = l.Debit, CreatedBy = user });
        _db.JournalEntries.Add(rev);
        return rev;
    }

    private async Task<string> NextNumberAsync(DateTime date)
    {
        var day = date.ToString("yyyyMMdd");
        var count = await _db.JournalEntries.CountAsync(j => j.Number.StartsWith($"JE-{day}-"));
        return $"JE-{day}-{count + 1:D4}";
    }
}
