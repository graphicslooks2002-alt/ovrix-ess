namespace Ovrix.Api.Domain;

// Organisation hierarchy (blueprint 5.1): Organisation > Company > Branch > Warehouse.

public class Organisation : Entity
{
    public string Name { get; set; } = "";
    public List<Company> Companies { get; set; } = new();
}

public class Company : Entity
{
    public Guid OrganisationId { get; set; }
    public string Name { get; set; } = "";
    public List<Branch> Branches { get; set; } = new();
}

public class Branch : Entity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public List<Warehouse> Warehouses { get; set; } = new();
}

public class Warehouse : Entity
{
    public Guid BranchId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>Blueprint 5.2 warehouse setting. Blocks stock going below zero when false.</summary>
    public bool AllowNegativeStock { get; set; }
}

public class AppUser : Entity
{
    public string Username { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string FullName { get; set; } = "";
    public UserRole Role { get; set; }
    public Guid? BranchId { get; set; }
    public bool IsActive { get; set; } = true;
}
