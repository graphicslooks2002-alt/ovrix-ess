namespace Ovrix.Api.Domain;

public class Uom : Entity
{
    public string Code { get; set; } = "";   // KG, GM, PCS, LTR
    public string Name { get; set; } = "";
}

/// <summary>Item / product master (blueprint 6). One stock UOM. Cost views kept per item for MVP.</summary>
public class Item : Entity
{
    public string Sku { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string NameUr { get; set; } = "";
    public ItemType Type { get; set; }
    public Guid StockUomId { get; set; }
    public Uom? StockUom { get; set; }

    public decimal SellingPrice { get; set; }
    /// <summary>Standard recipe/approved cost benchmark (blueprint 7.6).</summary>
    public decimal StandardCost { get; set; }
    /// <summary>Latest estimated cost from most recent purchase (blueprint 7.6).</summary>
    public decimal LatestCost { get; set; }
    /// <summary>Fallback rate used only when no tax rule matches (legacy/simple items).</summary>
    public decimal TaxRatePct { get; set; }
    /// <summary>Tax group the tax engine resolves rules against (blueprint §13.2), e.g. STANDARD / ZERO / EXEMPT.</summary>
    public string TaxGroup { get; set; } = "STANDARD";

    public bool TrackStock { get; set; } = true;
    /// <summary>
    /// True = produced in batches and sold from finished stock (bakery/central kitchen), so a sale
    /// consumes this item itself. False = made to order, so a sale explodes the recipe (restaurant).
    /// </summary>
    public bool MakeToStock { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Versioned, lockable recipe / BOM (blueprint 7.1-7.2). Never overwritten; new version per change.</summary>
public class Recipe : Entity
{
    public Guid ItemId { get; set; }          // finished or semi-finished output
    public Item? Item { get; set; }
    public int Version { get; set; } = 1;
    public RecipeStatus Status { get; set; } = RecipeStatus.Draft;
    public DateTime EffectiveFrom { get; set; } = DateTime.UtcNow;
    public DateTime? EffectiveTo { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public List<RecipeLine> Lines { get; set; } = new();
}

public class RecipeLine : Entity
{
    public Guid RecipeId { get; set; }
    public Guid ComponentItemId { get; set; }
    public Item? ComponentItem { get; set; }
    public decimal Qty { get; set; }
    /// <summary>Standard wastage % added to gross required qty (blueprint 7.4).</summary>
    public decimal WastagePct { get; set; }
}
