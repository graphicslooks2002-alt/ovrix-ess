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
    }
}
