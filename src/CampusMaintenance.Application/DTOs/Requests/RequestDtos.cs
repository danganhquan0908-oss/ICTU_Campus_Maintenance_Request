using System.ComponentModel.DataAnnotations;
using CampusMaintenance.Domain.Enums;

namespace CampusMaintenance.Application.DTOs.Requests;

public sealed class CreateMaintenanceRequestDto
{
    public int? RoomId { get; set; }
    [MaxLength(64)]
    public string? QrToken { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn hạng mục thiết bị.")]
    public int CategoryId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mô tả sự cố.")]
    [StringLength(1000, MinimumLength = 5, ErrorMessage = "Mô tả sự cố cần từ 5 đến 1.000 ký tự.")]
    public string Description { get; set; } = string.Empty;

    [MaxLength(160)]
    public string? ReporterContact { get; set; }

    /// <summary>
    /// Must be true if EmergencyGuardrail soft-gate detected hazard keywords and student confirmed it is routine.
    /// </summary>
    public bool EmergencyAcknowledged { get; set; }
}

public sealed class EmergencyCheckRequest
{
    [Required]
    public string Description { get; set; } = string.Empty;
}

public sealed class EmergencyCheckResponse
{
    public bool IsPotentialEmergency { get; set; }
    public List<string> MatchedKeywords { get; set; } = [];
    public string EmergencyHotline { get; set; } = string.Empty;
    public string WarningMessageVi { get; set; } = string.Empty;
    public string WarningMessageEn { get; set; } = string.Empty;
}

public sealed class DuplicateHintDto
{
    public bool HasOpenRequests { get; set; }
    public int OpenCount { get; set; }
    public string RoomLabel { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string CategoryNameEn { get; set; } = string.Empty;
}

public sealed class RequestInformationDto
{
    [Required(ErrorMessage = "Vui lòng nhập nội dung cần sinh viên bổ sung.")]
    [StringLength(500, MinimumLength = 5)]
    public string Question { get; set; } = string.Empty;

    [Required]
    public string RowVersion { get; set; } = string.Empty;
}

public sealed class ClarifyRequestDto
{
    [Required(ErrorMessage = "Vui lòng nhập thông tin bổ sung.")]
    [StringLength(1000, MinimumLength = 3)]
    public string Clarification { get; set; } = string.Empty;

    [Required]
    public string RowVersion { get; set; } = string.Empty;
}

public sealed class AssignRequestDto
{
    [Required(ErrorMessage = "Bắt buộc chọn Tổ/Đội bảo trì (R03).")]
    [Range(1, int.MaxValue, ErrorMessage = "Tổ/Đội bảo trì không hợp lệ.")]
    public int TeamId { get; set; }

    [Required(ErrorMessage = "Bắt buộc chọn Độ ưu tiên (R03).")]
    public PriorityLevel? Priority { get; set; }

    public int? TechnicianId { get; set; }

    [MaxLength(300)]
    public string? AccessNote { get; set; }

    [MaxLength(500)]
    public string? Note { get; set; }

    [Required]
    public string RowVersion { get; set; } = string.Empty;
}

public sealed class ReassignRequestDto
{
    [Required]
    [Range(1, int.MaxValue)]
    public int TeamId { get; set; }

    [Required]
    public PriorityLevel? Priority { get; set; }

    public int? TechnicianId { get; set; }

    [MaxLength(300)]
    public string? AccessNote { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập lý do điều chỉnh phân công.")]
    [StringLength(500, MinimumLength = 3)]
    public string Reason { get; set; } = string.Empty;

    [Required]
    public string RowVersion { get; set; } = string.Empty;
}

public sealed class StartWorkDto
{
    [MaxLength(500)]
    public string? Note { get; set; }

    [Required]
    public string RowVersion { get; set; } = string.Empty;
}

public sealed class AddProgressNoteDto
{
    [Required(ErrorMessage = "Vui lòng nhập ghi chú tiến độ.")]
    [StringLength(1000, MinimumLength = 3)]
    public string Note { get; set; } = string.Empty;

    [Required]
    public string RowVersion { get; set; } = string.Empty;
}

public sealed class MarkResolvedDto
{
    [Required(ErrorMessage = "Bắt buộc nhập ghi chú kết quả sửa chữa.")]
    [StringLength(1000, MinimumLength = 5, ErrorMessage = "Ghi chú kết quả sửa chữa cần từ 5 đến 1.000 ký tự.")]
    public string ResolutionNote { get; set; } = string.Empty;

    [Required]
    public string RowVersion { get; set; } = string.Empty;
}

public sealed class CloseRequestDto
{
    [MaxLength(500)]
    public string? ClosureReason { get; set; }

    [Required]
    public string RowVersion { get; set; } = string.Empty;
}

public sealed class ReturnToInProgressDto
{
    [Required(ErrorMessage = "Bắt buộc nhập lý do trả phiếu xử lý lại.")]
    [StringLength(500, MinimumLength = 5)]
    public string Reason { get; set; } = string.Empty;

    [Required]
    public string RowVersion { get; set; } = string.Empty;
}

public sealed class CancelRequestDto
{
    [Required(ErrorMessage = "Bắt buộc nhập lý do hủy phiếu.")]
    [StringLength(500, MinimumLength = 5)]
    public string Reason { get; set; } = string.Empty;

    public int? DuplicateOfRequestId { get; set; }

    [Required]
    public string RowVersion { get; set; } = string.Empty;
}

public sealed class RequestAttachmentDto
{
    public int Id { get; set; }
    public AttachmentStage Stage { get; set; }
    public string StageLabel => Stage.ToString();
    public string FileUrl { get; set; } = string.Empty;
    public string MediaType { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public string? UploadedByName { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class RequestStatusLogDto
{
    public int Id { get; set; }
    public int ActorId { get; set; }
    public string? ActorName { get; set; }
    public string? ActorRole { get; set; }
    public string EventType { get; set; } = string.Empty;
    public RequestStatus? FromStatus { get; set; }
    public RequestStatus? ToStatus { get; set; }
    public PriorityLevel? FromPriority { get; set; }
    public PriorityLevel? ToPriority { get; set; }
    public string? FieldName { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class MaintenanceRequestDto
{
    public int Id { get; set; }
    public string TicketCode { get; set; } = string.Empty;

    public int RoomId { get; set; }
    public string BuildingCode { get; set; } = string.Empty;
    public string BuildingName { get; set; } = string.Empty;
    public string RoomNumber { get; set; } = string.Empty;
    public int Floor { get; set; }

    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string CategoryNameEn { get; set; } = string.Empty;

    public int ReporterId { get; set; }
    public string ReporterName { get; set; } = string.Empty;
    public string ReporterAccountCode { get; set; } = string.Empty;
    public string ReporterContact { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public int? AssignedTeamId { get; set; }
    public string? AssignedTeamCode { get; set; }
    public string? AssignedTeamName { get; set; }
    public string? AssignedTeamNameEn { get; set; }

    public int? AssignedTechnicianId { get; set; }
    public string? AssignedTechnicianName { get; set; }

    public PriorityLevel? FinalPriority { get; set; }
    public string? PriorityLabel => FinalPriority?.ToString();
    public string? AccessNote { get; set; }

    public RequestStatus Status { get; set; }
    public string StatusLabel => Status.ToString();

    public string? ResolutionNote { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public bool IsStaleResolved { get; set; }
    public int ResolvedWorkingDaysElapsed { get; set; }

    public DateTime? ClosedAt { get; set; }
    public string? ClosedByCoordinatorName { get; set; }
    public string? ClosureReason { get; set; }

    public int? DuplicateOfRequestId { get; set; }
    public string? DuplicateOfTicketCode { get; set; }

    // Coordinator decision-support indicators (hidden/0 for Students per R05)
    public int OpenSimilarCount { get; set; }
    public int RecentClosedFaultCount { get; set; }

    public string RowVersion { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public List<RequestAttachmentDto> Attachments { get; set; } = [];
    public List<RequestStatusLogDto> StatusLogs { get; set; } = [];
}

public sealed class MaintenanceSummaryDto
{
    public int TotalRequests { get; set; }
    public int ReceivedCount { get; set; }
    public int NeedsInformationCount { get; set; }
    public int AssignedCount { get; set; }
    public int InProgressCount { get; set; }
    public int ResolvedCount { get; set; }
    public int StaleResolvedCount { get; set; }
    public int ClosedCount { get; set; }
    public int CancelledCount { get; set; }

    // Core KPI metrics aligned with Team 5 Evaluation Plan (SM-1..SM-5)
    public double? MedianAssignmentMinutes { get; set; }
    public double ClarificationRatePercent { get; set; }
    public double ProgressUpdateRatePercent { get; set; }
    public double ReworkRatePercent { get; set; }
    public double? MedianVerificationHours { get; set; }
}
