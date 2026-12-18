using CampusMaintenance.Domain.Entities;
using CampusMaintenance.Domain.Enums;
using CampusMaintenance.Domain.Exceptions;

namespace CampusMaintenance.Domain.States;

public interface IRequestState
{
    RequestStatus Status { get; }
    bool CanTransitionTo(RequestStatus nextStatus);

    void RequestInformation(MaintenanceRequest request, int coordinatorId, string question);
    void ProvideInformation(MaintenanceRequest request, int studentId, string clarification);
    void Assign(MaintenanceRequest request, int coordinatorId, int teamId, string teamName, PriorityLevel priority, int? technicianId, string? accessNote, string? note);
    void StartWork(MaintenanceRequest request, int technicianId, string? note);
    void AddProgressNote(MaintenanceRequest request, int actorId, string note);
    void MarkResolved(MaintenanceRequest request, int actorId, string resolutionNote);
    void Close(MaintenanceRequest request, int coordinatorId, string? closureReason);
    void ReturnToInProgress(MaintenanceRequest request, int coordinatorId, string reason);
    void Cancel(MaintenanceRequest request, int coordinatorId, string reason, int? duplicateOfRequestId, string? duplicateOfTicketCode);
    void UpdateAssignment(MaintenanceRequest request, int coordinatorId, int teamId, string teamName, PriorityLevel priority, int? technicianId, string? accessNote, string reason);
}

public abstract class RequestStateBase : IRequestState
{
    public abstract RequestStatus Status { get; }
    public abstract bool CanTransitionTo(RequestStatus nextStatus);

    protected CampusMaintenanceDomainException InvalidAction(string action) =>
        new($"Không thể thực hiện thao tác '{action}' khi phiếu đang ở trạng thái {Status}.");

    public virtual void RequestInformation(MaintenanceRequest request, int coordinatorId, string question) => throw InvalidAction("Yêu cầu bổ sung thông tin");
    public virtual void ProvideInformation(MaintenanceRequest request, int studentId, string clarification) => throw InvalidAction("Bổ sung thông tin");
    public virtual void Assign(MaintenanceRequest request, int coordinatorId, int teamId, string teamName, PriorityLevel priority, int? technicianId, string? accessNote, string? note) => throw InvalidAction("Phân công xử lý");
    public virtual void StartWork(MaintenanceRequest request, int technicianId, string? note) => throw InvalidAction("Bắt đầu xử lý");
    public virtual void AddProgressNote(MaintenanceRequest request, int actorId, string note) => throw InvalidAction("Thêm ghi chú tiến độ");
    public virtual void MarkResolved(MaintenanceRequest request, int actorId, string resolutionNote) => throw InvalidAction("Báo đã khắc phục");
    public virtual void Close(MaintenanceRequest request, int coordinatorId, string? closureReason) => throw InvalidAction("Đóng phiếu");
    public virtual void ReturnToInProgress(MaintenanceRequest request, int coordinatorId, string reason) => throw InvalidAction("Trả lại xử lý");
    public virtual void Cancel(MaintenanceRequest request, int coordinatorId, string reason, int? duplicateOfRequestId, string? duplicateOfTicketCode) => throw InvalidAction("Hủy phiếu");
    public virtual void UpdateAssignment(MaintenanceRequest request, int coordinatorId, int teamId, string teamName, PriorityLevel priority, int? technicianId, string? accessNote, string reason) => throw InvalidAction("Điều chỉnh phân công");
}

public sealed class ReceivedState : RequestStateBase
{
    public static readonly ReceivedState Instance = new();
    public override RequestStatus Status => RequestStatus.Received;

    public override bool CanTransitionTo(RequestStatus nextStatus) =>
        nextStatus is RequestStatus.NeedsInformation or RequestStatus.Assigned or RequestStatus.Cancelled;

    public override void RequestInformation(MaintenanceRequest request, int coordinatorId, string question)
    {
        if (string.IsNullOrWhiteSpace(question))
            throw new CampusMaintenanceDomainException("Vui lòng nhập nội dung cần sinh viên bổ sung.");

        request.TransitionTo(RequestStatus.NeedsInformation, coordinatorId, question.Trim(), "REQUEST_INFO");
    }

    public override void Assign(
        MaintenanceRequest request,
        int coordinatorId,
        int teamId,
        string teamName,
        PriorityLevel priority,
        int? technicianId,
        string? accessNote,
        string? note)
    {
        if (teamId <= 0)
            throw new CampusMaintenanceDomainException("Bắt buộc chọn Tổ/Đội bảo trì trước khi phân công (R03).");
        if (!Enum.IsDefined(priority))
            throw new CampusMaintenanceDomainException("Bắt buộc chọn Độ ưu tiên hợp lệ trước khi phân công (R03).");

        var oldPriority = request.FinalPriority;
        request.AssignedTeamId = teamId;
        request.AssignedTechnicianId = technicianId;
        request.FinalPriority = priority;
        request.AccessNote = string.IsNullOrWhiteSpace(accessNote) ? request.AccessNote : accessNote.Trim();

        var summary = string.IsNullOrWhiteSpace(note)
            ? $"Phân công cho {teamName} với mức ưu tiên {priority}."
            : note.Trim();

        request.TransitionTo(
            RequestStatus.Assigned,
            coordinatorId,
            summary,
            eventType: "ASSIGNED",
            fromPriority: oldPriority,
            toPriority: priority,
            fieldName: "Team/Priority",
            oldValue: "Unassigned",
            newValue: $"{teamName}|{priority}");
    }

    public override void Cancel(MaintenanceRequest request, int coordinatorId, string reason, int? duplicateOfRequestId, string? duplicateOfTicketCode)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new CampusMaintenanceDomainException("Lý do hủy phiếu không được để trống.");

        request.DuplicateOfRequestId = duplicateOfRequestId;
        request.ClosureReason = reason.Trim();
        request.ClosedByCoordinatorId = coordinatorId;
        request.ClosedAt = DateTime.UtcNow;

        var note = duplicateOfRequestId.HasValue && !string.IsNullOrWhiteSpace(duplicateOfTicketCode)
            ? $"{reason.Trim()} (Trùng phiếu {duplicateOfTicketCode})"
            : reason.Trim();

        request.TransitionTo(
            RequestStatus.Cancelled,
            coordinatorId,
            note,
            eventType: duplicateOfRequestId.HasValue ? "CANCELLED_DUPLICATE" : "CANCELLED",
            fieldName: duplicateOfRequestId.HasValue ? "DuplicateOfRequestId" : null,
            oldValue: null,
            newValue: duplicateOfTicketCode);
    }
}

public sealed class NeedsInformationState : RequestStateBase
{
    public static readonly NeedsInformationState Instance = new();
    public override RequestStatus Status => RequestStatus.NeedsInformation;

    public override bool CanTransitionTo(RequestStatus nextStatus) =>
        nextStatus is RequestStatus.Received or RequestStatus.Cancelled;

    public override void ProvideInformation(MaintenanceRequest request, int studentId, string clarification)
    {
        if (string.IsNullOrWhiteSpace(clarification) || clarification.Trim().Length < 3)
            throw new CampusMaintenanceDomainException("Nội dung bổ sung thông tin phải có ít nhất 3 ký tự.");

        var trimmed = clarification.Trim();
        request.Description = $"{request.Description}\n[Bổ sung]: {trimmed}";
        request.TransitionTo(RequestStatus.Received, studentId, trimmed, "CLARIFICATION_PROVIDED");
    }

    public override void Cancel(MaintenanceRequest request, int coordinatorId, string reason, int? duplicateOfRequestId, string? duplicateOfTicketCode)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new CampusMaintenanceDomainException("Lý do hủy phiếu không được để trống.");

        request.DuplicateOfRequestId = duplicateOfRequestId;
        request.ClosureReason = reason.Trim();
        request.ClosedByCoordinatorId = coordinatorId;
        request.ClosedAt = DateTime.UtcNow;

        var note = duplicateOfRequestId.HasValue && !string.IsNullOrWhiteSpace(duplicateOfTicketCode)
            ? $"{reason.Trim()} (Trùng phiếu {duplicateOfTicketCode})"
            : reason.Trim();

        request.TransitionTo(
            RequestStatus.Cancelled,
            coordinatorId,
            note,
            eventType: duplicateOfRequestId.HasValue ? "CANCELLED_DUPLICATE" : "CANCELLED",
            fieldName: duplicateOfRequestId.HasValue ? "DuplicateOfRequestId" : null,
            oldValue: null,
            newValue: duplicateOfTicketCode);
    }
}

public sealed class AssignedState : RequestStateBase
{
    public static readonly AssignedState Instance = new();
    public override RequestStatus Status => RequestStatus.Assigned;

    public override bool CanTransitionTo(RequestStatus nextStatus) => nextStatus == RequestStatus.InProgress;

    public override void StartWork(MaintenanceRequest request, int technicianId, string? note)
    {
        if (!request.AssignedTeamId.HasValue || !request.FinalPriority.HasValue)
            throw new CampusMaintenanceDomainException("Phiếu chưa có đủ Tổ/Đội và Độ ưu tiên nên không thể bắt đầu xử lý (R03).");

        if (!request.AssignedTechnicianId.HasValue && technicianId > 0)
        {
            request.AssignedTechnicianId = technicianId;
        }

        var message = string.IsNullOrWhiteSpace(note)
            ? "Kỹ thuật viên tiếp nhận và bắt đầu kiểm tra/sửa chữa."
            : note.Trim();

        request.TransitionTo(RequestStatus.InProgress, technicianId, message, "WORK_STARTED");
    }

    public override void UpdateAssignment(
        MaintenanceRequest request,
        int coordinatorId,
        int teamId,
        string teamName,
        PriorityLevel priority,
        int? technicianId,
        string? accessNote,
        string reason)
    {
        if (teamId <= 0 || !Enum.IsDefined(priority))
            throw new CampusMaintenanceDomainException("Tổ/Đội bảo trì và Độ ưu tiên không hợp lệ.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new CampusMaintenanceDomainException("Vui lòng nhập lý do điều chỉnh phân công.");

        var oldTeam = request.AssignedTeam?.Name ?? $"Team#{request.AssignedTeamId}";
        var oldPriority = request.FinalPriority;
        request.AssignedTeamId = teamId;
        request.AssignedTechnicianId = technicianId;
        request.FinalPriority = priority;
        if (accessNote is not null)
            request.AccessNote = string.IsNullOrWhiteSpace(accessNote) ? null : accessNote.Trim();

        request.RecordMutationLog(
            coordinatorId,
            eventType: "REASSIGNED",
            fromPriority: oldPriority,
            toPriority: priority,
            fieldName: "Team/Priority",
            oldValue: $"{oldTeam}|{oldPriority}",
            newValue: $"{teamName}|{priority}",
            note: reason.Trim());
    }
}

public sealed class InProgressState : RequestStateBase
{
    public static readonly InProgressState Instance = new();
    public override RequestStatus Status => RequestStatus.InProgress;

    public override bool CanTransitionTo(RequestStatus nextStatus) => nextStatus == RequestStatus.Resolved;

    public override void AddProgressNote(MaintenanceRequest request, int actorId, string note)
    {
        if (string.IsNullOrWhiteSpace(note) || note.Trim().Length < 3)
            throw new CampusMaintenanceDomainException("Ghi chú tiến độ cần có ít nhất 3 ký tự.");

        request.RecordMutationLog(actorId, "PROGRESS_NOTE", request.FinalPriority, request.FinalPriority, null, null, null, note.Trim());
    }

    public override void MarkResolved(MaintenanceRequest request, int actorId, string resolutionNote)
    {
        if (string.IsNullOrWhiteSpace(resolutionNote) || resolutionNote.Trim().Length < 5 || resolutionNote.Trim().Length > 1000)
            throw new CampusMaintenanceDomainException("Bắt buộc nhập ghi chú kết quả sửa chữa từ 5 đến 1.000 ký tự.");

        var trimmed = resolutionNote.Trim();
        request.ResolutionNote = trimmed;
        request.ResolvedAt = DateTime.UtcNow;
        request.StaleReminderSentAt = null;
        request.TransitionTo(RequestStatus.Resolved, actorId, trimmed, "RESOLVED");
    }

    public override void UpdateAssignment(
        MaintenanceRequest request,
        int coordinatorId,
        int teamId,
        string teamName,
        PriorityLevel priority,
        int? technicianId,
        string? accessNote,
        string reason)
    {
        if (teamId <= 0 || !Enum.IsDefined(priority))
            throw new CampusMaintenanceDomainException("Tổ/Đội bảo trì và Độ ưu tiên không hợp lệ.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new CampusMaintenanceDomainException("Vui lòng nhập lý do điều chỉnh phân công.");

        var oldTeam = request.AssignedTeam?.Name ?? $"Team#{request.AssignedTeamId}";
        var oldPriority = request.FinalPriority;
        request.AssignedTeamId = teamId;
        request.AssignedTechnicianId = technicianId;
        request.FinalPriority = priority;
        if (accessNote is not null)
            request.AccessNote = string.IsNullOrWhiteSpace(accessNote) ? null : accessNote.Trim();

        request.RecordMutationLog(
            coordinatorId,
            eventType: "REASSIGNED",
            fromPriority: oldPriority,
            toPriority: priority,
            fieldName: "Team/Priority",
            oldValue: $"{oldTeam}|{oldPriority}",
            newValue: $"{teamName}|{priority}",
            note: reason.Trim());
    }
}

public sealed class ResolvedState : RequestStateBase
{
    public static readonly ResolvedState Instance = new();
    public override RequestStatus Status => RequestStatus.Resolved;

    public override bool CanTransitionTo(RequestStatus nextStatus) =>
        nextStatus is RequestStatus.Closed or RequestStatus.InProgress;

    public override void Close(MaintenanceRequest request, int coordinatorId, string? closureReason)
    {
        var reason = string.IsNullOrWhiteSpace(closureReason)
            ? "Điều phối viên đã kiểm tra kết quả sửa chữa và xác nhận đóng phiếu."
            : closureReason.Trim();

        request.ClosedAt = DateTime.UtcNow;
        request.ClosedByCoordinatorId = coordinatorId;
        request.ClosureReason = reason;
        request.TransitionTo(RequestStatus.Closed, coordinatorId, reason, "CLOSED");
    }

    public override void ReturnToInProgress(MaintenanceRequest request, int coordinatorId, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 5)
            throw new CampusMaintenanceDomainException("Bắt buộc nhập lý do trả phiếu xử lý lại (ít nhất 5 ký tự).");

        request.ResolvedAt = null;
        request.StaleReminderSentAt = null;
        request.TransitionTo(RequestStatus.InProgress, coordinatorId, reason.Trim(), "REOPENED_BY_COORDINATOR");
    }
}

public sealed class ClosedState : RequestStateBase
{
    public static readonly ClosedState Instance = new();
    public override RequestStatus Status => RequestStatus.Closed;
    public override bool CanTransitionTo(RequestStatus nextStatus) => false;
}

public sealed class CancelledState : RequestStateBase
{
    public static readonly CancelledState Instance = new();
    public override RequestStatus Status => RequestStatus.Cancelled;
    public override bool CanTransitionTo(RequestStatus nextStatus) => false;
}

public static class RequestStateFactory
{
    public static IRequestState GetState(RequestStatus status) => status switch
    {
        RequestStatus.Received => ReceivedState.Instance,
        RequestStatus.NeedsInformation => NeedsInformationState.Instance,
        RequestStatus.Assigned => AssignedState.Instance,
        RequestStatus.InProgress => InProgressState.Instance,
        RequestStatus.Resolved => ResolvedState.Instance,
        RequestStatus.Closed => ClosedState.Instance,
        RequestStatus.Cancelled => CancelledState.Instance,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Trạng thái phiếu không hợp lệ.")
    };
}
