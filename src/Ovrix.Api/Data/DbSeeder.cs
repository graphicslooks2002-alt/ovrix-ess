using Microsoft.EntityFrameworkCore;
using Ovrix.Api.Domain;
using Ovrix.Api.Security;

namespace Ovrix.Api.Data;

/// <summary>Seeds a runnable demo: one branch, UOMs, raw + finished items, a locked pizza recipe, opening stock, users.</summary>
public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        if (await db.Organisations.AnyAsync()) return;

        var org = new Organisation { Name = "Ovrix Foods" };
        var company = new Company { OrganisationId = org.Id, Name = "Ovrix Foods (Pvt) Ltd" };
        var branch = new Branch { CompanyId = company.Id, Code = "BR01", Name = "Main Branch" };
        var warehouse = new Warehouse { BranchId = branch.Id, Code = "WH01", Name = "Main Store", AllowNegativeStock = false };
        db.AddRange(org, company, branch, warehouse);

        // Chart of Accounts (POSTING_MATRIX.md).
        Account A(string code, string name, AccountType type) { var a = new Account { Code = code, Name = name, Type = type }; db.Accounts.Add(a); return a; }
        var acInventory = A(Coa.Inventory, "Inventory", AccountType.Asset);
        A(Coa.Wip, "Work in Progress", AccountType.Asset);
        var acOpening = A(Coa.OpeningEquity, "Opening Balance Equity", AccountType.Equity);
        A(Coa.Cash, "Cash on Hand", AccountType.Asset);
        A(Coa.PettyCash, "Petty Cash", AccountType.Asset);
        A(Coa.Bank, "Bank", AccountType.Asset);
        A(Coa.OwnerCapital, "Owner's Capital", AccountType.Equity);
        A(Coa.OperatingExpense, "Operating Expense", AccountType.Expense);
        A(Coa.AccountsReceivable, "Accounts Receivable", AccountType.Asset);
        A(Coa.InputTax, "Input Tax (recoverable)", AccountType.Asset);
        A(Coa.AccountsPayable, "Accounts Payable", AccountType.Liability);
        A(Coa.Grni, "Goods Received Not Invoiced", AccountType.Liability);
        A(Coa.OutputTax, "Output Tax Payable", AccountType.Liability);
        A(Coa.SalesRevenue, "Sales Revenue", AccountType.Income);
        A(Coa.Cogs, "Cost of Goods Sold", AccountType.Expense);
        A(Coa.WastageExpense, "Wastage Expense", AccountType.Expense);
        A(Coa.InventoryAdjustment, "Inventory Adjustment", AccountType.Expense);
        A(Coa.PriceVariance, "Purchase Price Variance", AccountType.Expense);

        var kg = new Uom { Code = "KG", Name = "Kilogram" };
        var gm = new Uom { Code = "GM", Name = "Gram" };
        var pcs = new Uom { Code = "PCS", Name = "Pieces" };
        db.AddRange(kg, gm, pcs);

        // Raw materials (costed by purchase cost).
        var flour = Raw("RM-FLOUR", "Flour", kg.Id, 150m);
        var cheese = Raw("RM-CHEESE", "Cheese", kg.Id, 900m);
        var sauce = Raw("RM-SAUCE", "Pizza Sauce", kg.Id, 400m);
        var sugar = Raw("RM-SUGAR", "Sugar", kg.Id, 200m);
        var box = new Item { Sku = "PK-BOX", NameEn = "Pizza Box", NameUr = "پیزا باکس", Type = ItemType.Packaging, StockUomId = pcs.Id, LatestCost = 25m, StandardCost = 25m, TrackStock = true };

        // Finished product (costed by recipe).
        var pizza = new Item { Sku = "FG-PIZZA-M", NameEn = "Margherita Pizza (M)", NameUr = "مارگریٹا پیزا", Type = ItemType.Finished, StockUomId = pcs.Id, SellingPrice = 950m, TaxRatePct = 16m, TrackStock = true };

        // Resale item (costed by its own purchase cost, no recipe).
        var cola = new Item { Sku = "RS-COLA", NameEn = "Cola 345ml", NameUr = "کولا", Type = ItemType.Resale, StockUomId = pcs.Id, SellingPrice = 120m, LatestCost = 70m, StandardCost = 70m, TaxRatePct = 16m, TrackStock = true };

        // Bakery item: produced in batches and sold from finished stock (central-kitchen flow).
        var cake = new Item { Sku = "FG-CAKE", NameEn = "Chocolate Cake", NameUr = "چاکلیٹ کیک", Type = ItemType.Finished, StockUomId = pcs.Id, SellingPrice = 1200m, TaxRatePct = 16m, TrackStock = true, MakeToStock = true };

        db.AddRange(flour, cheese, sauce, sugar, box, pizza, cola, cake);

        // Locked recipe for the pizza (qty in the component's stock UOM).
        var recipe = new Recipe
        {
            ItemId = pizza.Id,
            Version = 1,
            Status = RecipeStatus.Locked,
            EffectiveFrom = DateTime.UtcNow.AddDays(-30),
            ApprovedBy = "seed",
            ApprovedAt = DateTime.UtcNow.AddDays(-30),
        };
        recipe.Lines.Add(new RecipeLine { RecipeId = recipe.Id, ComponentItemId = flour.Id, Qty = 0.250m, WastagePct = 5 });
        recipe.Lines.Add(new RecipeLine { RecipeId = recipe.Id, ComponentItemId = cheese.Id, Qty = 0.150m, WastagePct = 3 });
        recipe.Lines.Add(new RecipeLine { RecipeId = recipe.Id, ComponentItemId = sauce.Id, Qty = 0.080m, WastagePct = 2 });
        recipe.Lines.Add(new RecipeLine { RecipeId = recipe.Id, ComponentItemId = box.Id, Qty = 1m, WastagePct = 0 });
        db.Add(recipe);

        // Locked recipe for the cake (produced in batches, then sold from stock).
        var cakeRecipe = new Recipe
        {
            ItemId = cake.Id,
            Version = 1,
            Status = RecipeStatus.Locked,
            EffectiveFrom = DateTime.UtcNow.AddDays(-30),
            ApprovedBy = "seed",
            ApprovedAt = DateTime.UtcNow.AddDays(-30),
        };
        cakeRecipe.Lines.Add(new RecipeLine { RecipeId = cakeRecipe.Id, ComponentItemId = flour.Id, Qty = 0.400m, WastagePct = 5 });
        cakeRecipe.Lines.Add(new RecipeLine { RecipeId = cakeRecipe.Id, ComponentItemId = sugar.Id, Qty = 0.250m, WastagePct = 2 });
        cakeRecipe.Lines.Add(new RecipeLine { RecipeId = cakeRecipe.Id, ComponentItemId = box.Id, Qty = 1m, WastagePct = 0 });
        db.Add(cakeRecipe);

        // Opening stock (immutable ledger movements) with batch + expiry for FEFO.
        void Open(Item it, decimal qty, string? batch, DateTime? expiry) => db.StockMovements.Add(new StockMovement
        {
            ItemId = it.Id, WarehouseId = warehouse.Id, Type = MovementType.OpeningStock,
            Qty = qty, UnitCost = it.LatestCost, BatchNo = batch, ExpiryDate = expiry,
            SourceDocType = "Seed", BusinessDate = DateTime.UtcNow.AddDays(-30), CreatedBy = "seed"
        });
        var now = DateTime.UtcNow;
        Open(flour, 20, "FL-NEAR", now.AddDays(5));    // near expiry — FEFO consumes this first
        Open(flour, 30, "FL-FRESH", now.AddDays(60));
        Open(cheese, 20, "CH-01", now.AddDays(20));
        Open(sauce, 15, "SC-01", now.AddDays(45));
        Open(sugar, 40, "SG-01", now.AddDays(180));
        Open(box, 500, null, null);                    // packaging: no expiry
        Open(cola, 200, "CO-01", now.AddDays(120));

        // Opening balance journal so the books balance from day one (Dr Inventory / Cr Opening Equity).
        var openingValue = flour.LatestCost * 50 + cheese.LatestCost * 20 + sauce.LatestCost * 15
                           + sugar.LatestCost * 40 + box.LatestCost * 500 + cola.LatestCost * 200;
        var opening = new JournalEntry
        {
            Number = "JE-OPENING-0001", EntryDate = DateTime.UtcNow.AddDays(-30),
            Memo = "Opening stock", DocumentType = "Seed", BranchId = branch.Id, CreatedBy = "seed",
        };
        opening.Lines.Add(new JournalLine { JournalEntryId = opening.Id, AccountId = acInventory.Id, Debit = openingValue, CreatedBy = "seed" });
        opening.Lines.Add(new JournalLine { JournalEntryId = opening.Id, AccountId = acOpening.Id, Credit = openingValue, CreatedBy = "seed" });
        db.JournalEntries.Add(opening);

        db.AddRange(
            new AppUser { Username = "admin", FullName = "System Admin", Role = UserRole.Admin, PasswordHash = PasswordHasher.Hash("admin123"), BranchId = branch.Id },
            new AppUser { Username = "cashier", FullName = "Front Cashier", Role = UserRole.Cashier, PasswordHash = PasswordHasher.Hash("cashier123"), BranchId = branch.Id }
        );

        db.Suppliers.Add(new Supplier { Code = "SUP01", Name = "Fresh Foods Distributors", Phone = "0300-1234567", PaymentTermsDays = 30, TaxRatePct = 16 });

        // Tax rules (blueprint §13) — configurable + effective-dated, never hard-coded.
        var from = DateTime.UtcNow.AddYears(-1);
        db.TaxRules.AddRange(
            new TaxRule { Name = "Sales tax standard", Type = TaxType.SalesTax, DocType = TaxDocType.Sale, ItemTaxGroup = "STANDARD", Rate = 16, IsInclusive = false, IsRecoverable = true, EffectiveFrom = from, CreatedBy = "seed" },
            new TaxRule { Name = "Sales tax zero-rated", Type = TaxType.SalesTax, DocType = TaxDocType.Sale, ItemTaxGroup = "ZERO", Rate = 0, IsInclusive = false, IsRecoverable = true, EffectiveFrom = from, CreatedBy = "seed" },
            new TaxRule { Name = "Sales tax exempt", Type = TaxType.SalesTax, DocType = TaxDocType.Sale, ItemTaxGroup = "EXEMPT", Rate = 0, IsInclusive = false, IsRecoverable = false, EffectiveFrom = from, CreatedBy = "seed" },
            new TaxRule { Name = "Input tax standard", Type = TaxType.SalesTax, DocType = TaxDocType.Purchase, ItemTaxGroup = "STANDARD", Rate = 16, IsInclusive = false, IsRecoverable = true, EffectiveFrom = from, CreatedBy = "seed" }
        );

        await db.SaveChangesAsync();
    }

    private static Item Raw(string sku, string name, Guid uom, decimal cost) => new()
    {
        Sku = sku, NameEn = name, NameUr = name, Type = ItemType.RawMaterial,
        StockUomId = uom, LatestCost = cost, StandardCost = cost, TrackStock = true
    };
}
