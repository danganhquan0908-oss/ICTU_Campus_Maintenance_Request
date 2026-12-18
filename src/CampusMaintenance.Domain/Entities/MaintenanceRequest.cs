using CampusMaintenance.Domain.Enums;
using CampusMaintenance.Domain.States;

namespace CampusMaintenance.Domain.Entities;

/// <summary>
/// Aggregate root for a campus maintenance request.
/// All lifecycle mutations delegate strictly to IRequestState guards and append immutable audit entries (R06).
/// </summary>
public class MaintenanceRequest
{
    private IRequestState? _state;

    public int Id { get; set; }
    public string TicketCode { get; set; } = string.Empty;

    public int RoomId { get; set; }
    public Room? Room { get; set; }

    public int CategoryId { get; set; }
    public EquipmentCategory? Category { get; set; }

    public int ReporterId { get; set; }
    public User? Reporter { get; set; }
    public string ReporterContact { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public int? AssignedTeamId { get; set; }
    public MaintenanceTeam? AssignedTeam { get; set; }

    public int? AssignedTechnicianId { get; set; }
    public User? AssignedTechnician { get; set; }

    public PriorityLevel? FinalPriority { get; set; }
    public string? AccessNote { get; set; }

    public RequestStatus Status { get; set; } = RequestStatus.Received;

    public string? ResolutionNote { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime? StaleReminderSentAt { get; set; }

    public DateTime? ClosedAt { get; set; }
    public int? ClosedByCoordinatorId { get; set; }
    public User? ClosedByCoordinator { get; set; }
    public string? ClosureReason { get; set; }

    public int? DuplicateOfRequestId { get; set; }
    public MaintenanceRequest? DuplicateOfRequest { get; set; }

    public byte[] RowVersion { get; set; } = Guid.NewGuid().ToByteArray();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public ICollection<RequestAttachment> Attachments { get; set; } = new List<RequestAttachment>();
    public ICollection<RequestStatusLog> StatusLogs { get; set; } = new List<RequestStatusLog>();

    public IRequestState CurrentState => _state ??= RequestStateFactory.GetState(Status);

    public void RequestInformation(int coordinatorId, string question) =>
        CurrentState.RequestInformation(this, coordinatorId, question);

    public void ProvideInformation(int studentId, string clarification) =>
        CurrentState.ProvideInformation(this, studentId, clarification);

    public void Assign(int coordinatorId, int teamId, string teamName, PriorityLevel priority, int? technicianId, string? accessNote, string? note) =>
        CurrentState.Assign(this, coordinatorId, teamId, teamName, priority, technicianId, accessNote, note);

    public void UpdateAssignment(int coordinatorId, int teamId, string teamName, PriorityLevel priority, int? technicianId, string? accessNote, string reason) =>
        CurrentState.UpdateAssignment(this, coordinatorId, teamId, teamName, priority, technicianId, accessNote, reason);

    public void StartWork(int technicianId, string? note = null) =>
        CurrentState.StartWork(this, technicianId, note);

    public void AddProgressNote(int actorId, string note) =>
        CurrentState.AddProgressNote(this, actorId, note);

    public void MarkResolved(int actorId, string resolutionNote) =>
        CurrentState.MarkResolved(this, actorId, resolutionNote);

    public void Close(int coordinatorId, string? closureReason = null) =>
        CurrentState.Close(this, coordinatorId, closureReason);

    public void ReturnToInProgress(int coordinatorId, string reason) =>
        CurrentState.ReturnToInProgress(this, coordinatorId, reason);

    public void Cancel(int coordinatorId, string reason, int? duplicateOfRequestId = null, string? duplicateOfTicketCode = null) =>
        CurrentState.Cancel(this, coordinatorId, reason, duplicateOfRequestId, duplicateOfTicketCode);

    internal void TransitionTo(
        RequestStatus nextStatus,
        int actorId,
        string? note,
        string eventType = "STATUS",
        PriorityLevel? fromPriority = null,
        PriorityLevel? toPriority = null,
        string? fieldName = null,
        string? oldValue = null,
        string? newValue = null)
    {
        var oldStatus = Status;
        Status = nextStatus;
        _state = RequestStateFactory.GetState(nextStatus);
        RowVersion = Guid.NewGuid().ToByteArray();
        UpdatedAt = DateTime.UtcNow;

        StatusLogs.Add(new RequestStatusLog
        {
            RequestId = Id,
            Request = this,
            ActorId = actorId,
            EventType = eventType,
            FromStatus = oldStatus,
            ToStatus = nextStatus,
            FromPriority = fromPriority ?? FinalPriority,
            ToPriority = toPriority ?? FinalPriority,
            FieldName = fieldName,
            OldValue = oldValue,
            NewValue = newValue,
            Note = note,
            CreatedAt = DateTime.UtcNow
        });
    }

    internal void RecordMutationLog(
        int actorId,
        string eventType,
        PriorityLevel? fromPriority,
        PriorityLevel? toPriority,
        string? fieldName,
        string? oldValue,
        string? newValue,
        string? note)
    {
        RowVersion = Guid.NewGuid().ToByteArray();
        UpdatedAt = DateTime.UtcNow;

        StatusLogs.Add(new RequestStatusLog
        {
            RequestId = Id,
            Request = this,
            ActorId = actorId,
            EventType = eventType,
            FromStatus = Status,
            ToStatus = Status,
            FromPriority = fromPriority,
            ToPriority = toPriority,
            FieldName = fieldName,
            OldValue = oldValue,
            NewValue = newValue,
            Note = note,
            CreatedAt = DateTime.UtcNow
        });
    }
}
