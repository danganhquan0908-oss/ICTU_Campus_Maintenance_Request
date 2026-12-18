using CampusMaintenance.Application.DTOs.Requests;
using CampusMaintenance.Application.Interfaces;
using CampusMaintenance.Domain.Entities;
using CampusMaintenance.Domain.Enums;
using CampusMaintenance.Domain.Exceptions;
using CampusMaintenance.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace CampusMaintenance.Application.Services;

/// <summary>
/// Core application service implementing PRD v2.0 / CR-02 workflows for Students, Coordinators, and Technicians.
/// </summary>
public sealed class MaintenanceRequestService(
    ICampusMaintenanceDbContext context,
    IEmergencyGuardrailService emergencyGuardrail)
{
    public const int DefaultStaleResolvedWorkingDays = 3;
    public const int DefaultRecurrentFaultDays = 7;

    public async Task<MaintenanceRequest> CreateRequestAsync(
        int reporterId,
        CreateMaintenanceRequestDto dto,
        IReadOnlyCollection<RequestAttachment> attachments,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);

        var normalizedDescription = dto.Description?.Trim() ?? string.Empty;
        if (normalizedDescription.Length is < 5 or > 1000)
            throw new CampusMaintenanceDomainException("Mô tả sự cố cần từ 5 đến 1.000 ký tự.");

        var guardrailResult = await emergencyGuardrail.EvaluateAsync(normalizedDescription, cancellationToken);
        if (guardrailResult.IsPotentialEmergency && !dto.EmergencyAcknowledged)
        {
            throw new EmergencyGuardrailException(
                guardrailResult.WarningMessageVi,
                guardrailResult.MatchedKeywords,
                guardrailResult.EmergencyHotline);
        }

        MaintenanceRequest? created = null;
        await context.ExecuteSerializableTransactionAsync(async ct =>
        {
            var reporter = await context.Users.FirstOrDefaultAsync(u => u.Id == reporterId, ct)
                ?? throw new KeyNotFoundException("Không tìm thấy tài khoản sinh viên.");
            if (reporter.Role != UserRole.Student || reporter.Status != UserStatus.Active)
                throw new CampusMaintenanceDomainException("Chỉ tài khoản sinh viên đang hoạt động mới được gửi báo hỏng.");

            Room? room = null;
            if (dto.RoomId.HasValue && dto.RoomId.Value > 0)
            {
                room = await context.Rooms
                    .Include(r => r.Building)
                    .FirstOrDefaultAsync(r => r.Id == dto.RoomId.Value && r.IsActive, ct);
            }
            else if (!string.IsNullOrWhiteSpace(dto.QrToken))
            {
                var token = dto.QrToken.Trim().ToLowerInvariant();
                room = await context.Rooms
                    .Include(r => r.Building)
                    .FirstOrDefaultAsync(r => r.QrToken.ToLower() == token && r.IsActive, ct);
            }

            if (room is null || room.Building is null || !room.Building.IsActive)
                throw new CampusMaintenanceDomainException("Vui lòng chọn tòa nhà và phòng học hợp lệ (R01).");

            var category = await context.EquipmentCategories
                .FirstOrDefaultAsync(c => c.Id == dto.CategoryId && c.IsActive, ct)
                ?? throw new CampusMaintenanceDomainException("Vui lòng chọn hạng mục thiết bị hợp lệ.");

            var contact = !string.IsNullOrWhiteSpace(dto.ReporterContact)
                ? dto.ReporterContact.Trim()
                : (!string.IsNullOrWhiteSpace(reporter.Email) ? reporter.Email : reporter.Phone);

            if (string.IsNullOrWhiteSpace(contact))
                throw new CampusMaintenanceDomainException("Vui lòng nhập thông tin liên hệ (email hoặc số điện thoại) (R01).");

            var now = DateTime.UtcNow;
            var suffix = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
            var safeRoom = new string(room.RoomNumber.Where(char.IsLetterOrDigit).ToArray());
            if (string.IsNullOrWhiteSpace(safeRoom)) safeRoom = room.Id.ToString();

            created = new MaintenanceRequest
            {
                TicketCode = $"CMR-{now:yyyyMMdd}-{room.Building.Code.ToUpperInvariant()}-{safeRoom}-{suffix}",
                RoomId = room.Id,
                Room = room,
                CategoryId = category.Id,
                Category = category,
                ReporterId = reporter.Id,
                Reporter = reporter,
                ReporterContact = contact,
                Description = normalizedDescription,
                FinalPriority = null, // R03: Coordinator explicitly sets Team and Priority before work starts
                Status = RequestStatus.Received,
                RowVersion = Guid.NewGuid().ToByteArray(),
                CreatedAt = now,
                UpdatedAt = now
            };

            foreach (var attachment in attachments)
            {
                attachment.Stage = AttachmentStage.Reported;
                attachment.UploadedById = reporter.Id;
                attachment.CreatedAt = now;
                created.Attachments.Add(attachment);
            }

            created.StatusLogs.Add(new RequestStatusLog
            {
                ActorId = reporter.Id,
                Actor = reporter,
                EventType = "CREATED",
                FromStatus = null,
                ToStatus = RequestStatus.Received,
                Note = dto.EmergencyAcknowledged
                    ? "Sinh viên gửi báo hỏng (đã xác nhận không phải tình huống khẩn cấp)."
                    : "Sinh viên gửi báo hỏng.",
                CreatedAt = now
            });

            await context.AddAsync(created, ct);
            await context.SaveChangesAsync(ct);

            foreach (var attachment in created.Attachments)
            {
                attachment.FileUrl = $"/api/requests/{created.Id}/attachments/{attachment.Id}";
            }
        }, cancellationToken);

        return created ?? throw new InvalidOperationException("Không thể tạo phiếu báo hỏng.");
    }

    /// <summary>
    /// Privacy-safe aggregate hint for Students before submitting (FR-05 + R05).
    /// Returns ONLY open count for same Room + Category; never reveals reporter PII or ticket details.
    /// </summary>
    public async Task<DuplicateHintDto> GetDuplicateHintAsync(int roomId, int categoryId, CancellationToken cancellationToken = default)
    {
        var room = await context.Rooms
            .Include(r => r.Building)
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == roomId && r.IsActive, cancellationToken);

        var category = await context.EquipmentCategories
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == categoryId && c.IsActive, cancellationToken);

        if (room is null || category is null)
        {
            return new DuplicateHintDto { HasOpenRequests = false, OpenCount = 0 };
        }

        var openCount = await context.MaintenanceRequests
            .AsNoTracking()
            .CountAsync(r =>
                r.RoomId == roomId &&
                r.CategoryId == categoryId &&
                (r.Status == RequestStatus.Received ||
                 r.Status == RequestStatus.NeedsInformation ||
                 r.Status == RequestStatus.Assigned ||
                 r.Status == RequestStatus.InProgress),
                cancellationToken);

        return new DuplicateHintDto
        {
            HasOpenRequests = openCount > 0,
            OpenCount = openCount,
            RoomLabel = $"{room.Building?.Code} - {room.RoomNumber}",
            CategoryName = category.Name,
            CategoryNameEn = category.NameEn
        };
    }

    public async Task RequestInformationAsync(
        MaintenanceRequest request,
        int coordinatorId,
        RequestInformationDto dto,
        CancellationToken cancellationToken = default)
    {
        ValidateRowVersion(request, dto.RowVersion);
        request.RequestInformation(coordinatorId, dto.Question);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task ProvideClarificationAsync(
        MaintenanceRequest request,
        int studentId,
        ClarifyRequestDto dto,
        IReadOnlyCollection<RequestAttachment> attachments,
        CancellationToken cancellationToken = default)
    {
        if (request.ReporterId != studentId)
            throw new UnauthorizedAccessException("Chỉ sinh viên gửi phiếu mới được bổ sung thông tin cho phiếu này (R05).");

        ValidateRowVersion(request, dto.RowVersion);

        var guardrailResult = await emergencyGuardrail.EvaluateAsync(dto.Clarification, cancellationToken);
        if (guardrailResult.IsPotentialEmergency)
        {
            throw new EmergencyGuardrailException(
                guardrailResult.WarningMessageVi,
                guardrailResult.MatchedKeywords,
                guardrailResult.EmergencyHotline);
        }

        var now = DateTime.UtcNow;
        request.ProvideInformation(studentId, dto.Clarification);

        foreach (var attachment in attachments)
        {
            attachment.RequestId = request.Id;
            attachment.Stage = AttachmentStage.Clarification;
            attachment.UploadedById = studentId;
            attachment.CreatedAt = now;
            request.Attachments.Add(attachment);
        }

        await context.SaveChangesAsync(cancellationToken);

        if (attachments.Count > 0)
        {
            foreach (var attachment in attachments)
            {
                attachment.FileUrl = $"/api/requests/{request.Id}/attachments/{attachment.Id}";
            }
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task AssignAsync(
        MaintenanceRequest request,
        int coordinatorId,
        AssignRequestDto dto,
        CancellationToken cancellationToken = default)
    {
        ValidateRowVersion(request, dto.RowVersion);

        if (dto.TeamId <= 0 || !dto.Priority.HasValue || !Enum.IsDefined(dto.Priority.Value))
            throw new CampusMaintenanceDomainException("Bắt buộc chọn cả Tổ/Đội bảo trì và Độ ưu tiên trước khi phân công (R03).");

        var team = await context.MaintenanceTeams
            .FirstOrDefaultAsync(t => t.Id == dto.TeamId && t.IsActive, cancellationToken)
            ?? throw new CampusMaintenanceDomainException("Tổ/Đội bảo trì được chọn không tồn tại hoặc đã ngừng hoạt động.");

        User? technician = null;
        if (dto.TechnicianId.HasValue)
        {
            technician = await context.Users.FirstOrDefaultAsync(
                u => u.Id == dto.TechnicianId.Value && u.Role == UserRole.Technician && u.Status == UserStatus.Active,
                cancellationToken)
                ?? throw new CampusMaintenanceDomainException("Kỹ thuật viên được chọn không hợp lệ hoặc không hoạt động.");

            if (technician.MaintenanceTeamId != team.Id)
                throw new CampusMaintenanceDomainException("Kỹ thuật viên được chọn không thuộc Tổ/Đội bảo trì đang phân công.");
        }

        request.AssignedTeam = team;
        request.AssignedTechnician = technician;
        request.Assign(coordinatorId, team.Id, team.Name, dto.Priority.Value, technician?.Id, dto.AccessNote, dto.Note);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task ReassignAsync(
        MaintenanceRequest request,
        int coordinatorId,
        ReassignRequestDto dto,
        CancellationToken cancellationToken = default)
    {
        ValidateRowVersion(request, dto.RowVersion);

        if (dto.TeamId <= 0 || !dto.Priority.HasValue || !Enum.IsDefined(dto.Priority.Value))
            throw new CampusMaintenanceDomainException("Bắt buộc chọn Tổ/Đội bảo trì và Độ ưu tiên hợp lệ.");

        var team = await context.MaintenanceTeams
            .FirstOrDefaultAsync(t => t.Id == dto.TeamId && t.IsActive, cancellationToken)
            ?? throw new CampusMaintenanceDomainException("Tổ/Đội bảo trì không tồn tại hoặc đã ngừng hoạt động.");

        User? technician = null;
        if (dto.TechnicianId.HasValue)
        {
            technician = await context.Users.FirstOrDefaultAsync(
                u => u.Id == dto.TechnicianId.Value && u.Role == UserRole.Technician && u.Status == UserStatus.Active,
                cancellationToken)
                ?? throw new CampusMaintenanceDomainException("Kỹ thuật viên được chọn không hợp lệ.");

            if (technician.MaintenanceTeamId != team.Id)
                throw new CampusMaintenanceDomainException("Kỹ thuật viên phải thuộc Tổ/Đội được phân công.");
        }

        request.UpdateAssignment(coordinatorId, team.Id, team.Name, dto.Priority.Value, technician?.Id, dto.AccessNote, dto.Reason);
        request.AssignedTeam = team;
        request.AssignedTechnician = technician;
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task StartWorkAsync(
        MaintenanceRequest request,
        User actor,
        StartWorkDto dto,
        CancellationToken cancellationToken = default)
    {
        EnsureTechnicianOrCoordinatorAccess(request, actor, checkSpecificAssignee: true);
        ValidateRowVersion(request, dto.RowVersion);

        var technicianId = actor.Role == UserRole.Technician ? actor.Id : (request.AssignedTechnicianId ?? actor.Id);
        request.StartWork(technicianId, dto.Note);
        if (actor.Role == UserRole.Technician && request.AssignedTechnicianId == actor.Id)
        {
            request.AssignedTechnician = actor;
        }
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task AddProgressNoteAsync(
        MaintenanceRequest request,
        User actor,
        AddProgressNoteDto dto,
        CancellationToken cancellationToken = default)
    {
        EnsureTechnicianOrCoordinatorAccess(request, actor, checkSpecificAssignee: false);
        ValidateRowVersion(request, dto.RowVersion);

        request.AddProgressNote(actor.Id, dto.Note);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkResolvedAsync(
        MaintenanceRequest request,
        User actor,
        MarkResolvedDto dto,
        IReadOnlyCollection<RequestAttachment> afterRepairAttachments,
        CancellationToken cancellationToken = default)
    {
        EnsureTechnicianOrCoordinatorAccess(request, actor, checkSpecificAssignee: false);
        ValidateRowVersion(request, dto.RowVersion);

        var now = DateTime.UtcNow;
        request.MarkResolved(actor.Id, dto.ResolutionNote);

        foreach (var attachment in afterRepairAttachments)
        {
            attachment.RequestId = request.Id;
            attachment.Stage = AttachmentStage.AfterRepair;
            attachment.UploadedById = actor.Id;
            attachment.CreatedAt = now;
            request.Attachments.Add(attachment);
        }

        await context.SaveChangesAsync(cancellationToken);

        if (afterRepairAttachments.Count > 0)
        {
            foreach (var attachment in afterRepairAttachments)
            {
                attachment.FileUrl = $"/api/requests/{request.Id}/attachments/{attachment.Id}";
            }
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task CloseAsync(
        MaintenanceRequest request,
        int coordinatorId,
        CloseRequestDto dto,
        CancellationToken cancellationToken = default)
    {
        ValidateRowVersion(request, dto.RowVersion);
        request.Close(coordinatorId, dto.ClosureReason);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task ReturnToInProgressAsync(
        MaintenanceRequest request,
        int coordinatorId,
        ReturnToInProgressDto dto,
        CancellationToken cancellationToken = default)
    {
        ValidateRowVersion(request, dto.RowVersion);
        request.ReturnToInProgress(coordinatorId, dto.Reason);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task CancelAsync(
        MaintenanceRequest request,
        int coordinatorId,
        CancelRequestDto dto,
        CancellationToken cancellationToken = default)
    {
        ValidateRowVersion(request, dto.RowVersion);

        string? duplicateTicketCode = null;
        if (dto.DuplicateOfRequestId.HasValue)
        {
            if (dto.DuplicateOfRequestId.Value == request.Id)
                throw new CampusMaintenanceDomainException("Không thể liên kết phiếu trùng với chính nó.");

            var original = await context.MaintenanceRequests
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == dto.DuplicateOfRequestId.Value, cancellationToken)
                ?? throw new CampusMaintenanceDomainException("Không tìm thấy phiếu gốc để liên kết trùng lặp.");

            duplicateTicketCode = original.TicketCode;
        }

        request.Cancel(coordinatorId, dto.Reason, dto.DuplicateOfRequestId, duplicateTicketCode);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MaintenanceRequest>> FlagStaleResolvedRequestsAsync(
        DateTime nowUtc,
        int workingDaysThreshold = DefaultStaleResolvedWorkingDays,
        CancellationToken cancellationToken = default)
    {
        var resolvedRequests = await context.MaintenanceRequests
            .Where(r => r.Status == RequestStatus.Resolved && r.ResolvedAt != null)
            .ToListAsync(cancellationToken);

        var staleToRemind = resolvedRequests
            .Where(r =>
                r.ResolvedAt.HasValue &&
                WorkingDayCalculator.HasExceededWorkingDays(r.ResolvedAt.Value, nowUtc, workingDaysThreshold) &&
                (!r.StaleReminderSentAt.HasValue || (nowUtc - r.StaleReminderSentAt.Value).TotalHours >= 24))
            .ToList();

        foreach (var item in staleToRemind)
        {
            item.StaleReminderSentAt = nowUtc;
        }

        if (staleToRemind.Count > 0)
        {
            await context.SaveChangesAsync(cancellationToken);
        }

        return staleToRemind;
    }

    public async Task<MaintenanceSummaryDto> GetSummaryAsync(
        DateTime nowUtc,
        int staleWorkingDaysThreshold = DefaultStaleResolvedWorkingDays,
        CancellationToken cancellationToken = default)
    {
        var requests = await context.MaintenanceRequests
            .Include(r => r.StatusLogs)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var summary = new MaintenanceSummaryDto
        {
            TotalRequests = requests.Count,
            ReceivedCount = requests.Count(r => r.Status == RequestStatus.Received),
            NeedsInformationCount = requests.Count(r => r.Status == RequestStatus.NeedsInformation),
            AssignedCount = requests.Count(r => r.Status == RequestStatus.Assigned),
            InProgressCount = requests.Count(r => r.Status == RequestStatus.InProgress),
            ResolvedCount = requests.Count(r => r.Status == RequestStatus.Resolved),
            StaleResolvedCount = requests.Count(r =>
                r.Status == RequestStatus.Resolved &&
                r.ResolvedAt.HasValue &&
                WorkingDayCalculator.HasExceededWorkingDays(r.ResolvedAt.Value, nowUtc, staleWorkingDaysThreshold)),
            ClosedCount = requests.Count(r => r.Status == RequestStatus.Closed),
            CancelledCount = requests.Count(r => r.Status == RequestStatus.Cancelled)
        };

        var validRequests = requests.Where(r => r.Status != RequestStatus.Cancelled).ToList();
        if (validRequests.Count > 0)
        {
            var clarifiedCount = validRequests.Count(r => r.StatusLogs.Any(l => l.ToStatus == RequestStatus.NeedsInformation));
            summary.ClarificationRatePercent = Math.Round(clarifiedCount * 100.0 / validRequests.Count, 1);

            var assignmentMinutes = validRequests
                .Select(r =>
                {
                    var assignedLog = r.StatusLogs
                        .Where(l => l.ToStatus == RequestStatus.Assigned)
                        .OrderBy(l => l.CreatedAt)
                        .FirstOrDefault();
                    return assignedLog is null ? (double?)null : Math.Max(0, (assignedLog.CreatedAt - r.CreatedAt).TotalMinutes);
                })
                .Where(v => v.HasValue)
                .Select(v => v!.Value)
                .OrderBy(v => v)
                .ToList();

            summary.MedianAssignmentMinutes = ComputeMedian(assignmentMinutes);
        }

        var closedRequests = requests.Where(r => r.Status == RequestStatus.Closed).ToList();
        if (closedRequests.Count > 0)
        {
            var withIntermediateUpdate = closedRequests.Count(r =>
                r.StatusLogs.Any(l => l.EventType is "ASSIGNED" or "WORK_STARTED" or "PROGRESS_NOTE" or "RESOLVED"));
            summary.ProgressUpdateRatePercent = Math.Round(withIntermediateUpdate * 100.0 / closedRequests.Count, 1);

            var verificationHours = closedRequests
                .Where(r => r.ResolvedAt.HasValue && r.ClosedAt.HasValue && r.ClosedAt.Value >= r.ResolvedAt.Value)
                .Select(r => (r.ClosedAt!.Value - r.ResolvedAt!.Value).TotalHours)
                .OrderBy(v => v)
                .ToList();
            summary.MedianVerificationHours = ComputeMedian(verificationHours);
        }

        var everResolved = requests.Where(r => r.StatusLogs.Any(l => l.ToStatus == RequestStatus.Resolved)).ToList();
        if (everResolved.Count > 0)
        {
            var reworked = everResolved.Count(r => r.StatusLogs.Any(l => l.EventType == "REOPENED_BY_COORDINATOR"));
            summary.ReworkRatePercent = Math.Round(reworked * 100.0 / everResolved.Count, 1);
        }

        return summary;
    }

    private static void ValidateRowVersion(MaintenanceRequest request, string rowVersionBase64)
    {
        if (string.IsNullOrWhiteSpace(rowVersionBase64))
            throw new CampusMaintenanceDomainException("Thiếu mã phiên bản đồng bộ (RowVersion).");

        byte[] incoming;
        try
        {
            incoming = Convert.FromBase64String(rowVersionBase64.Trim());
        }
        catch (FormatException)
        {
            throw new CampusMaintenanceDomainException("Mã phiên bản đồng bộ (RowVersion) không đúng định dạng.");
        }

        if (!request.RowVersion.SequenceEqual(incoming))
        {
            throw new ConcurrencyConflictException("Phiếu vừa được người dùng khác cập nhật. Vui lòng tải lại dữ liệu mới nhất rồi thử lại.");
        }
    }

    private static void EnsureTechnicianOrCoordinatorAccess(MaintenanceRequest request, User actor, bool checkSpecificAssignee)
    {
        if (actor.Role is UserRole.Coordinator or UserRole.SuperAdmin)
            return;

        if (actor.Role != UserRole.Technician)
            throw new UnauthorizedAccessException("Bạn không có quyền xử lý kỹ thuật cho phiếu này (R05).");

        if (!request.AssignedTeamId.HasValue || actor.MaintenanceTeamId != request.AssignedTeamId)
            throw new UnauthorizedAccessException("Phiếu này không được phân công cho Tổ/Đội bảo trì của bạn (R05).");

        if (checkSpecificAssignee && request.AssignedTechnicianId.HasValue && request.AssignedTechnicianId.Value != actor.Id)
            throw new UnauthorizedAccessException("Phiếu này đã được chỉ định cho một kỹ thuật viên khác trong tổ.");
    }

    private static double? ComputeMedian(List<double> sorted)
    {
        if (sorted.Count == 0) return null;
        var mid = sorted.Count / 2;
        var raw = sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2.0;
        return Math.Round(raw, 1);
    }
}
