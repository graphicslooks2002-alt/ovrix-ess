using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Domain;

namespace Ovrix.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Organisation> Organisations => Set<Organisation>();
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<AppUser> Users => Set<AppUser>();

    public DbSet<Uom> Uoms => Set<Uom>();
    public DbSet<Item> Items => Set<Item>();
    public DbSet<Recipe> Recipes => Set<Recipe>();
    public DbSet<RecipeLine> RecipeLines => Set<RecipeLine>();

    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    public DbSet<CashShift> CashShifts => Set<CashShift>();
    public DbSet<SaleOrder> SaleOrders => Set<SaleOrder>();
    public DbSet<SaleLine> SaleLines => Set<SaleLine>();

    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();
    public DbSet<JournalLine> JournalLines => Set<JournalLine>();

    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<PurchaseRequisition> PurchaseRequisitions => Set<PurchaseRequisition>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderLine> PurchaseOrderLines => Set<PurchaseOrderLine>();
    public DbSet<GoodsReceipt> GoodsReceipts => Set<GoodsReceipt>();
    public DbSet<GrnLine> GrnLines => Set<GrnLine>();
    public DbSet<SupplierInvoice> SupplierInvoices => Set<SupplierInvoice>();
    public DbSet<SupplierInvoiceLine> SupplierInvoiceLines => Set<SupplierInvoiceLine>();
    public DbSet<SupplierPayment> SupplierPayments => Set<SupplierPayment>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Voucher> Vouchers => Set<Voucher>();
    public DbSet<TaxRule> TaxRules => Set<TaxRule>();
    public DbSet<ProductionOrder> ProductionOrders => Set<ProductionOrder>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        // Decimal precision — matters for money/qty across both SQLite and Postgres.
        foreach (var prop in b.Model.GetEntityTypes()
                     .SelectMany(t => t.GetProperties())
                     .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
        {
            prop.SetPrecision(18);
            prop.SetScale(4);
        }

        b.Entity<AppUser>().HasIndex(u => u.Username).IsUnique();
        b.Entity<Item>().HasIndex(i => i.Sku).IsUnique();
        b.Entity<StockMovement>().HasIndex(m => new { m.ItemId, m.WarehouseId });
        b.Entity<SaleOrder>().HasIndex(s => s.Number).IsUnique();

        b.Entity<Recipe>().HasMany(r => r.Lines).WithOne().HasForeignKey(l => l.RecipeId);
        b.Entity<SaleOrder>().HasMany(s => s.Lines).WithOne().HasForeignKey(l => l.SaleOrderId);

        b.Entity<Account>().HasIndex(a => a.Code).IsUnique();
        b.Entity<Account>().Ignore(a => a.IsDebitNormal);   // computed, not a column
        b.Entity<JournalEntry>().HasIndex(j => j.Number).IsUnique();
        b.Entity<JournalEntry>().HasMany(j => j.Lines).WithOne().HasForeignKey(l => l.JournalEntryId);

        b.Entity<AuditLog>().HasIndex(a => a.At);
        b.Entity<Voucher>().HasIndex(v => v.Number).IsUnique();
        b.Entity<TaxRule>().HasIndex(t => new { t.Type, t.DocType, t.EffectiveFrom });
        b.Entity<ProductionOrder>().HasIndex(p => p.Number).IsUnique();
        b.Entity<Supplier>().HasIndex(s => s.Code).IsUnique();
        b.Entity<PurchaseOrder>().HasIndex(p => p.Number).IsUnique();
        b.Entity<PurchaseOrder>().HasMany(p => p.Lines).WithOne().HasForeignKey(l => l.PurchaseOrderId);
        b.Entity<PurchaseRequisition>().HasMany(p => p.Lines).WithOne().HasForeignKey(l => l.PurchaseRequisitionId);
        b.Entity<GoodsReceipt>().HasIndex(g => g.Number).IsUnique();
        b.Entity<GoodsReceipt>().HasMany(g => g.Lines).WithOne().HasForeignKey(l => l.GoodsReceiptId);
        b.Entity<SupplierInvoice>().HasIndex(i => i.Number).IsUnique();
        b.Entity<SupplierInvoice>().HasMany(i => i.Lines).WithOne().HasForeignKey(l => l.SupplierInvoiceId);
    }
}
