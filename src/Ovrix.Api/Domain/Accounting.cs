namespace Ovrix.Api.Domain;

public enum AccountType { Asset, Liability, Equity, Income, Expense }

/// <summary>Chart-of-Accounts codes used by the posting matrix (POSTING_MATRIX.md).</summary>
public static class Coa
{
    public const string Cash = "1000";
    public const string PettyCash = "1005";
    public const string Bank = "1010";
    public const string AccountsReceivable = "1100";
    public const string Inventory = "1200";
    public const string Wip = "1250";
    public const string InputTax = "1300";
    public const string AccountsPayable = "2000";
    public const string Grni = "2050";
    public const string OutputTax = "2100";
    public const string OpeningEquity = "3000";
    public const string OwnerCapital = "3100";
    public const string SalesRevenue = "4000";
    public const string Cogs = "5000";
    public const string WastageExpense = "5100";
    public const string InventoryAdjustment = "5200";
    public const string PriceVariance = "5300";
    public const string OperatingExpense = "5400";
}

/// <summary>Chart of Accounts node (blueprint 15.2). Normal side derived from type.</summary>
public class Account : Entity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public AccountType Type { get; set; }
    /// <summary>True when the account increases on the debit side (Asset, Expense).</summary>
    public bool IsDebitNormal => Type is AccountType.Asset or AccountType.Expense;
}

/// <summary>
/// Immutable double-entry journal (blueprint 15.3-15.4). Debits must equal credits.
/// Posted entries are never edited; corrections post a linked reversing entry.
/// </summary>
public class JournalEntry : Entity
{
    public string Number { get; set; } = "";
    public DateTime EntryDate { get; set; } = DateTime.UtcNow;
    public string Memo { get; set; } = "";
    public string DocumentType { get; set; } = "";
    public Guid? DocumentId { get; set; }
    public Guid? BranchId { get; set; }
    /// <summary>Set when this entry reverses another (correction trail).</summary>
    public Guid? ReversesEntryId { get; set; }
    public List<JournalLine> Lines { get; set; } = new();
}

public class JournalLine : Entity
{
    public Guid JournalEntryId { get; set; }
    public Guid AccountId { get; set; }
    public Account? Account { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
}
