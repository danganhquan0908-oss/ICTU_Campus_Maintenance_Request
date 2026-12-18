using CampusMaintenance.Application.DTOs.Requests;
using CampusMaintenance.Domain.Entities;

namespace CampusMaintenance.Application.Interfaces;

public interface ICampusMaintenanceDbContext
{
    IQueryable<Building> Buildings { get; }
    IQueryable<Room> Rooms { get; }
    IQueryable<EquipmentCategory> EquipmentCategories { get; }
    IQueryable<MaintenanceTeam> MaintenanceTeams { get; }
    IQueryable<User> Users { get; }
    IQueryable<EmergencyKeyword> EmergencyKeywords { get; }
    IQueryable<MaintenanceRequest> MaintenanceRequests { get; }
    IQueryable<RequestAttachment> RequestAttachments { get; }
    IQueryable<RequestStatusLog> RequestStatusLogs { get; }

    Task AddAsync<TEntity>(TEntity entity, CancellationToken cancellationToken = default) where TEntity : class;
    void Update<TEntity>(TEntity entity) where TEntity : class;
    void Remove<TEntity>(TEntity entity) where TEntity : class;
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    Task ExecuteSerializableTransactionAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken = default);
}

public interface IPasswordHasher
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string passwordHash);
}

public interface IEmergencyGuardrailService
{
    string EmergencyHotline { get; }
    Task<EmergencyCheckResponse> EvaluateAsync(string description, CancellationToken cancellationToken = default);
}

public interface INotificationDispatcher
{
    Task DispatchRequestCreatedAsync(MaintenanceRequestDto request, CancellationToken cancellationToken = default);
    Task DispatchRequestUpdatedAsync(MaintenanceRequestDto request, string eventType, string? note = null, CancellationToken cancellationToken = default);
    Task DispatchStaleResolvedAlertAsync(int staleCount, IReadOnlyList<string> ticketCodes, CancellationToken cancellationToken = default);
}

public interface IMaintenanceEmailNotifier
{
    bool IsConfigured { get; }
    Task NotifyStatusUpdateAsync(
        string? recipientEmail,
        string recipientName,
        string ticketCode,
        string roomLabel,
        string statusLabel,
        string? detailNote,
        CancellationToken cancellationToken = default);
}
