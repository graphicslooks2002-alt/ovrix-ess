using Ovrix.Api.Data;
using Ovrix.Api.Domain;

namespace Ovrix.Api.Services;

/// <summary>
/// Writes append-only audit rows (§17.3). Add() only stages the row so it commits inside the
/// same transaction as the action being audited; the caller owns SaveChanges.
/// </summary>
public class AuditService
{
    private readonly AppDbContext _db;
    public AuditService(AppDbContext db) => _db = db;

    public void Add(string? user, string action, string entityType, Guid? entityId, string summary, Guid? branchId = null)
        => _db.AuditLogs.Add(new AuditLog
        {
            User = user ?? "system", Action = action, EntityType = entityType,
            EntityId = entityId, Summary = summary, BranchId = branchId,
        });
}
