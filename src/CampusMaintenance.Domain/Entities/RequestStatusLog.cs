using CampusMaintenance.Domain.Enums;

namespace CampusMaintenance.Domain.Entities;

/// <summary>
/// Immutable append-only audit trail entry for MaintenanceRequest changes (R06).
/// </summary>
public class RequestStatusLog
{
    public int Id { get; set; }
    public int RequestId { get; set; }
    public MaintenanceRequest? Request { get; set; }

    public int ActorId { get; set; }
    public User? Actor { get; set; }

    public string EventType { get; set; } = "STATUS";
    public RequestStatus? FromStatus { get; set; }
    public RequestStatus? ToStatus { get; set; }
    public PriorityLevel? FromPriority { get; set; }
    public PriorityLevel? ToPriority { get; set; }

    public string? FieldName { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
