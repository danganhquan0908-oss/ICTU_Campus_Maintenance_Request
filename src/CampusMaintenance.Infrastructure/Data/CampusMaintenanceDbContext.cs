using System.Data;
using CampusMaintenance.Application.Interfaces;
using CampusMaintenance.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusMaintenance.Infrastructure.Data;

public class CampusMaintenanceDbContext : DbContext, ICampusMaintenanceDbContext
{
    public CampusMaintenanceDbContext(DbContextOptions<CampusMaintenanceDbContext> options) : base(options)
    {
    }

    public DbSet<Building> Buildings => Set<Building>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<EquipmentCategory> EquipmentCategories => Set<EquipmentCategory>();
    public DbSet<MaintenanceTeam> MaintenanceTeams => Set<MaintenanceTeam>();
    public DbSet<User> Users => Set<User>();
    public DbSet<EmergencyKeyword> EmergencyKeywords => Set<EmergencyKeyword>();
    public DbSet<MaintenanceRequest> MaintenanceRequests => Set<MaintenanceRequest>();
    public DbSet<RequestAttachment> RequestAttachments => Set<RequestAttachment>();
    public DbSet<RequestStatusLog> RequestStatusLogs => Set<RequestStatusLog>();

    IQueryable<Building> ICampusMaintenanceDbContext.Buildings => Buildings;
    IQueryable<Room> ICampusMaintenanceDbContext.Rooms => Rooms;
    IQueryable<EquipmentCategory> ICampusMaintenanceDbContext.EquipmentCategories => EquipmentCategories;
    IQueryable<MaintenanceTeam> ICampusMaintenanceDbContext.MaintenanceTeams => MaintenanceTeams;
    IQueryable<User> ICampusMaintenanceDbContext.Users => Users;
    IQueryable<EmergencyKeyword> ICampusMaintenanceDbContext.EmergencyKeywords => EmergencyKeywords;
    IQueryable<MaintenanceRequest> ICampusMaintenanceDbContext.MaintenanceRequests => MaintenanceRequests;
    IQueryable<RequestAttachment> ICampusMaintenanceDbContext.RequestAttachments => RequestAttachments;
    IQueryable<RequestStatusLog> ICampusMaintenanceDbContext.RequestStatusLogs => RequestStatusLogs;

    async Task ICampusMaintenanceDbContext.AddAsync<TEntity>(TEntity entity, CancellationToken cancellationToken) where TEntity : class
    {
        await Set<TEntity>().AddAsync(entity, cancellationToken);
    }

    void ICampusMaintenanceDbContext.Update<TEntity>(TEntity entity) where TEntity : class
    {
        Set<TEntity>().Update(entity);
    }

    void ICampusMaintenanceDbContext.Remove<TEntity>(TEntity entity) where TEntity : class
    {
        Set<TEntity>().Remove(entity);
    }

    async Task ICampusMaintenanceDbContext.ExecuteSerializableTransactionAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken)
    {
        await using var transaction = await Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            await operation(cancellationToken);
            await SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CampusMaintenanceDbContext).Assembly);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        // R06: Enforce strict append-only immutability on RequestStatusLog at the persistence boundary.
        var tamperedLogs = ChangeTracker.Entries<RequestStatusLog>()
            .Any(entry => entry.State is EntityState.Modified or EntityState.Deleted);
        if (tamperedLogs)
        {
            throw new InvalidOperationException("Nhật ký lịch sử thay đổi là bất biến (append-only) và không thể sửa hoặc xóa (R06).");
        }

        foreach (var entry in ChangeTracker.Entries<MaintenanceRequest>())
        {
            if (entry.State == EntityState.Added && (entry.Entity.RowVersion is null || entry.Entity.RowVersion.Length == 0))
            {
                entry.Entity.RowVersion = Guid.NewGuid().ToByteArray();
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = DateTime.UtcNow;
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}
