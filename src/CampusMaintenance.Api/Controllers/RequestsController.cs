using System.Security.Claims;
using CampusMaintenance.Api.Services;
using CampusMaintenance.Application.DTOs.Common;
using CampusMaintenance.Application.DTOs.Requests;
using CampusMaintenance.Application.Interfaces;
using CampusMaintenance.Application.Services;
using CampusMaintenance.Domain.Entities;
using CampusMaintenance.Domain.Enums;
using CampusMaintenance.Domain.Services;
using CampusMaintenance.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusMaintenance.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class RequestsController(
    CampusMaintenanceDbContext context,
    MaintenanceRequestService requestService,
    IEmergencyGuardrailService emergencyGuardrail,
    RequestAttachmentStorage attachmentStorage,
    INotificationDispatcher notifications,
    IMaintenanceEmailNotifier emailNotifier,
    IConfiguration configuration) : ControllerBase
{
    private int StaleWorkingDaysThreshold =>
        configuration.GetValue("EmergencyGuardrail:StaleResolvedWorkingDays", MaintenanceRequestService.DefaultStaleResolvedWorkingDays);

    [HttpGet("emergency-config")]
    [AllowAnonymous]
    public IActionResult GetEmergencyConfig() => Ok(ApiResponse<object>.Ok(new
    {
        EmergencyHotline = emergencyGuardrail.EmergencyHotline,
        StaleResolvedWorkingDays = StaleWorkingDaysThreshold
    }));

    [HttpPost("check-emergency")]
    [Authorize]
    public async Task<IActionResult> CheckEmergency([FromBody] EmergencyCheckRequest request, CancellationToken cancellationToken)
    {
        var result = await emergencyGuardrail.EvaluateAsync(request.Description ?? string.Empty, cancellationToken);
        return Ok(ApiResponse<EmergencyCheckResponse>.Ok(result));
    }

    /// <summary>
    /// Privacy-safe open-request count hint for Students (FR-05 + R05).
    /// </summary>
    [HttpGet("duplicate-hint")]
    [Authorize]
    public async Task<IActionResult> GetDuplicateHint([FromQuery] int roomId, [FromQuery] int categoryId, CancellationToken cancellationToken)
    {
        if (roomId <= 0 || categoryId <= 0)
            return Ok(ApiResponse<DuplicateHintDto>.Ok(new DuplicateHintDto()));

        var hint = await requestService.GetDuplicateHintAsync(roomId, categoryId, cancellationToken);
        return Ok(ApiResponse<DuplicateHintDto>.Ok(hint));
    }

    /// <summary>
    /// Role-scoped list of maintenance requests (R05):
    /// - Student: ONLY own reported requests (zero cross-student visibility)
    /// - Technician: ONLY requests assigned to their MaintenanceTeam
    /// - Coordinator / SuperAdmin: all requests with filters + duplicate/recurrent indicators
    /// </summary>
    [HttpGet]
    [Authorize]
    public async Task<IActionResult> GetRequests(
        [FromQuery] string? scope,
        [FromQuery] RequestStatus? status,
        [FromQuery] PriorityLevel? priority,
        [FromQuery] string? buildingCode,
        [FromQuery] int? roomId,
        [FromQuery] int? teamId,
        [FromQuery] int? categoryId,
        [FromQuery] bool? staleOnly,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        var currentUser = await GetCurrentUserEntityAsync(cancellationToken);
        if (currentUser is null) return Unauthorized();

        var query = BuildFullQuery().AsNoTracking();

        var isCoordinatorView = currentUser.Role is UserRole.Coordinator or UserRole.SuperAdmin;

        if (currentUser.Role == UserRole.Student)
        {
            // Strict R05: Students view ONLY their own submitted requests
            query = query.Where(r => r.ReporterId == currentUser.Id);
        }
        else if (currentUser.Role == UserRole.Technician)
        {
            if (!currentUser.MaintenanceTeamId.HasValue)
                return Ok(ApiResponse<List<MaintenanceRequestDto>>.Ok([]));

            query = query.Where(r => r.AssignedTeamId == currentUser.MaintenanceTeamId.Value
                && (r.Status == RequestStatus.Assigned || r.Status == RequestStatus.InProgress || r.Status == RequestStatus.Resolved || r.Status == RequestStatus.Closed));
        }

        var normalizedScope = string.IsNullOrWhiteSpace(scope) ? null : scope.Trim().ToLowerInvariant();
        if (normalizedScope == "active")
        {
            query = query.Where(r => r.Status != RequestStatus.Closed && r.Status != RequestStatus.Cancelled);
        }
        else if (normalizedScope == "history")
        {
            query = query.Where(r => r.Status == RequestStatus.Closed || r.Status == RequestStatus.Cancelled);
        }

        if (status.HasValue) query = query.Where(r => r.Status == status.Value);
        if (priority.HasValue) query = query.Where(r => r.FinalPriority == priority.Value);
        if (roomId.HasValue) query = query.Where(r => r.RoomId == roomId.Value);
        if (teamId.HasValue) query = query.Where(r => r.AssignedTeamId == teamId.Value);
        if (categoryId.HasValue) query = query.Where(r => r.CategoryId == categoryId.Value);

        if (!string.IsNullOrWhiteSpace(buildingCode))
        {
            var code = buildingCode.Trim().ToLowerInvariant();
            query = query.Where(r => r.Room != null && r.Room.Building != null && r.Room.Building.Code.ToLower() == code);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(r =>
                r.TicketCode.ToLower().Contains(term) ||
                r.Description.ToLower().Contains(term) ||
                (r.Room != null && r.Room.RoomNumber.ToLower().Contains(term)) ||
                (r.Room != null && r.Room.Building != null && r.Room.Building.Code.ToLower().Contains(term)));
        }

        var list = currentUser.Role == UserRole.Technician
            ? await query
                .OrderBy(r => r.Status == RequestStatus.InProgress ? 0 : r.Status == RequestStatus.Assigned ? 1 : 2)
                .ThenBy(r => r.FinalPriority ?? PriorityLevel.Scheduled)
                .ThenBy(r => r.CreatedAt)
                .ToListAsync(cancellationToken)
            : await query
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync(cancellationToken);

        var nowUtc = DateTime.UtcNow;
        var thresholdDays = StaleWorkingDaysThreshold;

        Dictionary<(int RoomId, int CategoryId), int>? openCounts = null;
        Dictionary<(int RoomId, int CategoryId), int>? recentClosedCounts = null;

        if (isCoordinatorView)
        {
            var recentCutoff = nowUtc.AddDays(-MaintenanceRequestService.DefaultRecurrentFaultDays);
            var indicatorRows = await context.MaintenanceRequests
                .AsNoTracking()
                .Select(r => new { r.RoomId, r.CategoryId, r.Status, r.ClosedAt })
                .ToListAsync(cancellationToken);

            openCounts = indicatorRows
                .Where(r => r.Status is RequestStatus.Received or RequestStatus.NeedsInformation or RequestStatus.Assigned or RequestStatus.InProgress)
                .GroupBy(r => (r.RoomId, r.CategoryId))
                .ToDictionary(g => g.Key, g => g.Count());

            recentClosedCounts = indicatorRows
                .Where(r => r.Status == RequestStatus.Closed && r.ClosedAt.HasValue && r.ClosedAt.Value >= recentCutoff)
                .GroupBy(r => (r.RoomId, r.CategoryId))
                .ToDictionary(g => g.Key, g => g.Count());
        }

        var dtos = list.Select(item => MapToDto(item, nowUtc, thresholdDays, isCoordinatorView, openCounts, recentClosedCounts)).ToList();

        if (staleOnly == true)
        {
            dtos = dtos.Where(d => d.IsStaleResolved).ToList();
        }

        return Ok(ApiResponse<List<MaintenanceRequestDto>>.Ok(dtos));
    }

    [HttpGet("summary")]
    [Authorize(Roles = "Coordinator,SuperAdmin")]
    public async Task<IActionResult> GetSummary(CancellationToken cancellationToken)
    {
        var summary = await requestService.GetSummaryAsync(DateTime.UtcNow, StaleWorkingDaysThreshold, cancellationToken);
        return Ok(ApiResponse<MaintenanceSummaryDto>.Ok(summary));
    }

    [HttpGet("{id:int}")]
    [Authorize]
    public async Task<IActionResult> GetRequestById(int id, CancellationToken cancellationToken)
    {
        var currentUser = await GetCurrentUserEntityAsync(cancellationToken);
        if (currentUser is null) return Unauthorized();

        var entity = await BuildFullQuery().AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (entity is null) return NotFound(ApiResponse.Fail("Không tìm thấy phiếu báo hỏng."));

        if (!CanViewRequest(entity, currentUser))
            return Forbid();

        var isCoordinatorView = currentUser.Role is UserRole.Coordinator or UserRole.SuperAdmin;
        var dto = MapToDto(entity, DateTime.UtcNow, StaleWorkingDaysThreshold, isCoordinatorView);
        return Ok(ApiResponse<MaintenanceRequestDto>.Ok(dto));
    }

    [HttpGet("{id:int}/attachments/{attachmentId:int}")]
    [Authorize]
    public async Task<IActionResult> GetAttachment(int id, int attachmentId, CancellationToken cancellationToken)
    {
        var currentUser = await GetCurrentUserEntityAsync(cancellationToken);
        if (currentUser is null) return Unauthorized();

        var attachment = await context.RequestAttachments
            .Include(a => a.Request)
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == attachmentId && a.RequestId == id, cancellationToken);

        if (attachment?.Request is null)
            return NotFound(ApiResponse.Fail("Không tìm thấy ảnh đính kèm."));

        if (!CanViewRequest(attachment.Request, currentUser))
            return Forbid();

        Stream? stream;
        try
        {
            stream = attachmentStorage.OpenRead(attachment.StorageKey);
        }
        catch (InvalidDataException)
        {
            return NotFound(ApiResponse.Fail("Tệp đính kèm không hợp lệ."));
        }

        if (stream is null) return NotFound(ApiResponse.Fail("Tệp đính kèm không còn tồn tại."));

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers.CacheControl = "private, no-store";
        return File(stream, attachment.MediaType);
    }

    [HttpPost]
    [Authorize(Roles = "Student")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(18 * 1024 * 1024)]
    public async Task<IActionResult> CreateRequest(
        [FromForm] CreateMaintenanceRequestDto request,
        [FromForm] List<IFormFile>? attachments,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse.Fail("Dữ liệu báo hỏng chưa đầy đủ hoặc không hợp lệ (R01)."));

        if (!TryGetUserId(out var userId)) return Unauthorized();
        attachments ??= [];

        var stored = await SaveUploadedFilesAsync(attachments, cancellationToken);
        if (stored.Error is not null) return BadRequest(ApiResponse.Fail(stored.Error));

        try
        {
            var created = await requestService.CreateRequestAsync(userId, request, stored.Entities, cancellationToken);
            var full = await BuildFullQuery().AsNoTracking().FirstAsync(r => r.Id == created.Id, cancellationToken);
            var dto = MapToDto(full, DateTime.UtcNow, StaleWorkingDaysThreshold, isCoordinatorView: false);

            await notifications.DispatchRequestCreatedAsync(dto, cancellationToken);
            await emailNotifier.NotifyStatusUpdateAsync(
                dto.ReporterContact.Contains('@') ? dto.ReporterContact : full.Reporter?.Email,
                dto.ReporterName,
                dto.TicketCode,
                $"{dto.BuildingCode} - {dto.RoomNumber}",
                "Received (Đã tiếp nhận)",
                "Báo hỏng của bạn đã được tiếp nhận và đang chờ điều phối viên phân công.",
                cancellationToken);

            return CreatedAtAction(nameof(GetRequestById), new { id = dto.Id },
                ApiResponse<MaintenanceRequestDto>.Ok(dto, $"Gửi báo hỏng thành công. Mã phiếu: {dto.TicketCode}"));
        }
        catch
        {
            CleanupFiles(stored.Keys);
            throw;
        }
    }

    [HttpPost("{id:int}/request-info")]
    [Authorize(Roles = "Coordinator,SuperAdmin")]
    public async Task<IActionResult> RequestInformation(int id, [FromBody] RequestInformationDto dto, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest(ApiResponse.Fail("Vui lòng nhập nội dung cần bổ sung."));
        if (!TryGetUserId(out var coordinatorId)) return Unauthorized();

        var entity = await BuildFullQuery().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (entity is null) return NotFound(ApiResponse.Fail("Không tìm thấy phiếu báo hỏng."));

        await requestService.RequestInformationAsync(entity, coordinatorId, dto, cancellationToken);
        return await BroadcastAndReturnAsync(entity.Id, "REQUEST_INFO", dto.Question, notifyEmail: true, cancellationToken);
    }

    [HttpPost("{id:int}/clarify")]
    [Authorize(Roles = "Student")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(18 * 1024 * 1024)]
    public async Task<IActionResult> ProvideClarification(
        int id,
        [FromForm] ClarifyRequestDto dto,
        [FromForm] List<IFormFile>? attachments,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest(ApiResponse.Fail("Nội dung bổ sung không hợp lệ."));
        if (!TryGetUserId(out var studentId)) return Unauthorized();

        var entity = await BuildFullQuery().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (entity is null) return NotFound(ApiResponse.Fail("Không tìm thấy phiếu báo hỏng."));

        attachments ??= [];
        var stored = await SaveUploadedFilesAsync(attachments, cancellationToken);
        if (stored.Error is not null) return BadRequest(ApiResponse.Fail(stored.Error));

        try
        {
            await requestService.ProvideClarificationAsync(entity, studentId, dto, stored.Entities, cancellationToken);
            return await BroadcastAndReturnAsync(entity.Id, "CLARIFICATION_PROVIDED", dto.Clarification, notifyEmail: false, cancellationToken);
        }
        catch
        {
            CleanupFiles(stored.Keys);
            throw;
        }
    }

    [HttpPost("{id:int}/assign")]
    [Authorize(Roles = "Coordinator,SuperAdmin")]
    public async Task<IActionResult> Assign(int id, [FromBody] AssignRequestDto dto, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || dto.TeamId <= 0 || !dto.Priority.HasValue)
            return BadRequest(ApiResponse.Fail("Bắt buộc chọn đầy đủ Tổ/Đội bảo trì và Độ ưu tiên trước khi phân công (R03)."));
        if (!TryGetUserId(out var coordinatorId)) return Unauthorized();

        var entity = await BuildFullQuery().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (entity is null) return NotFound(ApiResponse.Fail("Không tìm thấy phiếu báo hỏng."));

        await requestService.AssignAsync(entity, coordinatorId, dto, cancellationToken);
        return await BroadcastAndReturnAsync(entity.Id, "ASSIGNED", dto.Note, notifyEmail: true, cancellationToken);
    }

    [HttpPut("{id:int}/assignment")]
    [Authorize(Roles = "Coordinator,SuperAdmin")]
    public async Task<IActionResult> Reassign(int id, [FromBody] ReassignRequestDto dto, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest(ApiResponse.Fail("Thông tin điều chỉnh phân công không hợp lệ."));
        if (!TryGetUserId(out var coordinatorId)) return Unauthorized();

        var entity = await BuildFullQuery().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (entity is null) return NotFound(ApiResponse.Fail("Không tìm thấy phiếu báo hỏng."));

        await requestService.ReassignAsync(entity, coordinatorId, dto, cancellationToken);
        return await BroadcastAndReturnAsync(entity.Id, "REASSIGNED", dto.Reason, notifyEmail: false, cancellationToken);
    }

    [HttpPost("{id:int}/start")]
    [Authorize(Roles = "Technician,Coordinator,SuperAdmin")]
    public async Task<IActionResult> StartWork(int id, [FromBody] StartWorkDto dto, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest(ApiResponse.Fail("Dữ liệu bắt đầu xử lý không hợp lệ."));
        var actor = await GetCurrentUserEntityAsync(cancellationToken);
        if (actor is null) return Unauthorized();

        var entity = await BuildFullQuery().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (entity is null) return NotFound(ApiResponse.Fail("Không tìm thấy phiếu báo hỏng."));

        await requestService.StartWorkAsync(entity, actor, dto, cancellationToken);
        return await BroadcastAndReturnAsync(entity.Id, "WORK_STARTED", dto.Note, notifyEmail: false, cancellationToken);
    }

    [HttpPost("{id:int}/progress-notes")]
    [Authorize(Roles = "Technician,Coordinator,SuperAdmin")]
    public async Task<IActionResult> AddProgressNote(int id, [FromBody] AddProgressNoteDto dto, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest(ApiResponse.Fail("Ghi chú tiến độ không hợp lệ."));
        var actor = await GetCurrentUserEntityAsync(cancellationToken);
        if (actor is null) return Unauthorized();

        var entity = await BuildFullQuery().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (entity is null) return NotFound(ApiResponse.Fail("Không tìm thấy phiếu báo hỏng."));

        await requestService.AddProgressNoteAsync(entity, actor, dto, cancellationToken);
        return await BroadcastAndReturnAsync(entity.Id, "PROGRESS_NOTE", dto.Note, notifyEmail: false, cancellationToken);
    }

    [HttpPost("{id:int}/resolve")]
    [Authorize(Roles = "Technician,Coordinator,SuperAdmin")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(18 * 1024 * 1024)]
    public async Task<IActionResult> MarkResolved(
        int id,
        [FromForm] MarkResolvedDto dto,
        [FromForm] List<IFormFile>? attachments,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest(ApiResponse.Fail("Bắt buộc nhập ghi chú kết quả sửa chữa (5–1.000 ký tự)."));
        var actor = await GetCurrentUserEntityAsync(cancellationToken);
        if (actor is null) return Unauthorized();

        var entity = await BuildFullQuery().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (entity is null) return NotFound(ApiResponse.Fail("Không tìm thấy phiếu báo hỏng."));

        attachments ??= [];
        var stored = await SaveUploadedFilesAsync(attachments, cancellationToken);
        if (stored.Error is not null) return BadRequest(ApiResponse.Fail(stored.Error));

        try
        {
            await requestService.MarkResolvedAsync(entity, actor, dto, stored.Entities, cancellationToken);
            return await BroadcastAndReturnAsync(entity.Id, "RESOLVED", dto.ResolutionNote, notifyEmail: false, cancellationToken);
        }
        catch
        {
            CleanupFiles(stored.Keys);
            throw;
        }
    }

    [HttpPost("{id:int}/close")]
    [Authorize(Roles = "Coordinator,SuperAdmin")]
    public async Task<IActionResult> Close(int id, [FromBody] CloseRequestDto dto, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest(ApiResponse.Fail("Dữ liệu đóng phiếu không hợp lệ."));
        if (!TryGetUserId(out var coordinatorId)) return Unauthorized();

        var entity = await BuildFullQuery().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (entity is null) return NotFound(ApiResponse.Fail("Không tìm thấy phiếu báo hỏng."));

        await requestService.CloseAsync(entity, coordinatorId, dto, cancellationToken);
        return await BroadcastAndReturnAsync(entity.Id, "CLOSED", dto.ClosureReason, notifyEmail: true, cancellationToken);
    }

    [HttpPost("{id:int}/return")]
    [Authorize(Roles = "Coordinator,SuperAdmin")]
    public async Task<IActionResult> ReturnToInProgress(int id, [FromBody] ReturnToInProgressDto dto, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest(ApiResponse.Fail("Vui lòng nhập lý do trả phiếu xử lý lại."));
        if (!TryGetUserId(out var coordinatorId)) return Unauthorized();

        var entity = await BuildFullQuery().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (entity is null) return NotFound(ApiResponse.Fail("Không tìm thấy phiếu báo hỏng."));

        await requestService.ReturnToInProgressAsync(entity, coordinatorId, dto, cancellationToken);
        return await BroadcastAndReturnAsync(entity.Id, "REOPENED_BY_COORDINATOR", dto.Reason, notifyEmail: false, cancellationToken);
    }

    [HttpPost("{id:int}/cancel")]
    [Authorize(Roles = "Coordinator,SuperAdmin")]
    public async Task<IActionResult> Cancel(int id, [FromBody] CancelRequestDto dto, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest(ApiResponse.Fail("Bắt buộc nhập lý do hủy phiếu."));
        if (!TryGetUserId(out var coordinatorId)) return Unauthorized();

        var entity = await BuildFullQuery().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (entity is null) return NotFound(ApiResponse.Fail("Không tìm thấy phiếu báo hỏng."));

        await requestService.CancelAsync(entity, coordinatorId, dto, cancellationToken);
        return await BroadcastAndReturnAsync(entity.Id, "CANCELLED", dto.Reason, notifyEmail: true, cancellationToken);
    }

    private async Task<IActionResult> BroadcastAndReturnAsync(
        int requestId,
        string eventType,
        string? note,
        bool notifyEmail,
        CancellationToken cancellationToken)
    {
        var reloaded = await BuildFullQuery().AsNoTracking().FirstAsync(r => r.Id == requestId, cancellationToken);
        var isCoord = User.IsInRole(UserRole.Coordinator.ToString()) || User.IsInRole(UserRole.SuperAdmin.ToString());
        var dto = MapToDto(reloaded, DateTime.UtcNow, StaleWorkingDaysThreshold, isCoord);

        await notifications.DispatchRequestUpdatedAsync(dto, eventType, note, cancellationToken);

        if (notifyEmail)
        {
            await emailNotifier.NotifyStatusUpdateAsync(
                dto.ReporterContact.Contains('@') ? dto.ReporterContact : reloaded.Reporter?.Email,
                dto.ReporterName,
                dto.TicketCode,
                $"{dto.BuildingCode} - {dto.RoomNumber}",
                dto.StatusLabel,
                note ?? dto.ResolutionNote ?? dto.ClosureReason,
                cancellationToken);
        }

        return Ok(ApiResponse<MaintenanceRequestDto>.Ok(dto, "Cập nhật phiếu thành công."));
    }

    private IQueryable<MaintenanceRequest> BuildFullQuery() => context.MaintenanceRequests
        .AsSplitQuery()
        .Include(r => r.Room).ThenInclude(room => room!.Building)
        .Include(r => r.Category)
        .Include(r => r.Reporter)
        .Include(r => r.AssignedTeam)
        .Include(r => r.AssignedTechnician)
        .Include(r => r.ClosedByCoordinator)
        .Include(r => r.DuplicateOfRequest)
        .Include(r => r.Attachments).ThenInclude(a => a.UploadedBy)
        .Include(r => r.StatusLogs).ThenInclude(l => l.Actor);

    private bool TryGetUserId(out int userId) => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);

    private async Task<User?> GetCurrentUserEntityAsync(CancellationToken ct)
    {
        if (!TryGetUserId(out var id)) return null;
        return await context.Users.FirstOrDefaultAsync(u => u.Id == id && u.Status == UserStatus.Active, ct);
    }

    private static bool CanViewRequest(MaintenanceRequest request, User user) => user.Role switch
    {
        UserRole.Coordinator or UserRole.SuperAdmin => true,
        UserRole.Student => request.ReporterId == user.Id,
        UserRole.Technician => user.MaintenanceTeamId.HasValue && request.AssignedTeamId == user.MaintenanceTeamId.Value,
        _ => false
    };

    private async Task<(List<RequestAttachment> Entities, List<string> Keys, string? Error)> SaveUploadedFilesAsync(
        List<IFormFile> files,
        CancellationToken ct)
    {
        var entities = new List<RequestAttachment>();
        var keys = new List<string>();
        if (files.Count == 0) return (entities, keys, null);

        try
        {
            await RequestAttachmentStorage.ValidateBatchAsync(files, ct);
            foreach (var file in files)
            {
                var saved = await attachmentStorage.SaveAsync(file, ct);
                keys.Add(saved.StorageKey);
                entities.Add(new RequestAttachment
                {
                    StorageKey = saved.StorageKey,
                    MediaType = saved.MediaType,
                    FileSize = saved.FileSize,
                    FileUrl = string.Empty
                });
            }
            return (entities, keys, null);
        }
        catch (InvalidDataException ex)
        {
            CleanupFiles(keys);
            return ([], [], ex.Message);
        }
    }

    private void CleanupFiles(IEnumerable<string> keys)
    {
        foreach (var key in keys) attachmentStorage.Delete(key);
    }

    private static MaintenanceRequestDto MapToDto(
        MaintenanceRequest r,
        DateTime nowUtc,
        int staleWorkingDaysThreshold,
        bool isCoordinatorView,
        Dictionary<(int RoomId, int CategoryId), int>? openCounts = null,
        Dictionary<(int RoomId, int CategoryId), int>? recentClosedCounts = null)
    {
        var resolvedWorkingDays = r.Status == RequestStatus.Resolved && r.ResolvedAt.HasValue
            ? WorkingDayCalculator.CountWorkingDaysElapsed(r.ResolvedAt.Value, nowUtc)
            : 0;

        var openSimilar = 0;
        var recentClosed = 0;
        if (isCoordinatorView)
        {
            if (openCounts is not null && openCounts.TryGetValue((r.RoomId, r.CategoryId), out var totalOpen))
            {
                var isSelfOpen = r.Status is RequestStatus.Received or RequestStatus.NeedsInformation or RequestStatus.Assigned or RequestStatus.InProgress;
                openSimilar = Math.Max(0, totalOpen - (isSelfOpen ? 1 : 0));
            }
            if (recentClosedCounts is not null && recentClosedCounts.TryGetValue((r.RoomId, r.CategoryId), out var closedCount))
            {
                recentClosed = r.Status == RequestStatus.Closed ? Math.Max(0, closedCount - 1) : closedCount;
            }
        }

        return new MaintenanceRequestDto
        {
            Id = r.Id,
            TicketCode = r.TicketCode,
            RoomId = r.RoomId,
            BuildingCode = r.Room?.Building?.Code ?? string.Empty,
            BuildingName = r.Room?.Building?.Name ?? string.Empty,
            RoomNumber = r.Room?.RoomNumber ?? string.Empty,
            Floor = r.Room?.Floor ?? 0,
            CategoryId = r.CategoryId,
            CategoryName = r.Category?.Name ?? string.Empty,
            CategoryNameEn = r.Category?.NameEn ?? string.Empty,
            ReporterId = r.ReporterId,
            ReporterName = r.Reporter?.FullName ?? string.Empty,
            ReporterAccountCode = r.Reporter?.AccountCode ?? string.Empty,
            ReporterContact = r.ReporterContact,
            Description = r.Description,
            AssignedTeamId = r.AssignedTeamId,
            AssignedTeamCode = r.AssignedTeam?.Code,
            AssignedTeamName = r.AssignedTeam?.Name,
            AssignedTeamNameEn = r.AssignedTeam?.NameEn,
            AssignedTechnicianId = r.AssignedTechnicianId,
            AssignedTechnicianName = r.AssignedTechnician?.FullName,
            FinalPriority = r.FinalPriority,
            AccessNote = r.AccessNote,
            Status = r.Status,
            ResolutionNote = r.ResolutionNote,
            ResolvedAt = r.ResolvedAt,
            IsStaleResolved = r.Status == RequestStatus.Resolved && resolvedWorkingDays >= staleWorkingDaysThreshold,
            ResolvedWorkingDaysElapsed = resolvedWorkingDays,
            ClosedAt = r.ClosedAt,
            ClosedByCoordinatorName = r.ClosedByCoordinator?.FullName,
            ClosureReason = r.ClosureReason,
            DuplicateOfRequestId = r.DuplicateOfRequestId,
            DuplicateOfTicketCode = r.DuplicateOfRequest?.TicketCode,
            OpenSimilarCount = openSimilar,
            RecentClosedFaultCount = recentClosed,
            RowVersion = Convert.ToBase64String(r.RowVersion),
            CreatedAt = r.CreatedAt,
            UpdatedAt = r.UpdatedAt,
            Attachments = r.Attachments
                .OrderBy(a => a.CreatedAt)
                .Select(a => new RequestAttachmentDto
                {
                    Id = a.Id,
                    Stage = a.Stage,
                    FileUrl = $"/api/requests/{r.Id}/attachments/{a.Id}",
                    MediaType = a.MediaType,
                    FileSize = a.FileSize,
                    UploadedByName = a.UploadedBy?.FullName,
                    CreatedAt = a.CreatedAt
                })
                .ToList(),
            StatusLogs = r.StatusLogs
                .OrderBy(l => l.CreatedAt)
                .ThenBy(l => l.Id)
                .Select(l => new RequestStatusLogDto
                {
                    Id = l.Id,
                    ActorId = l.ActorId,
                    ActorName = l.Actor?.FullName,
                    ActorRole = l.Actor?.Role.ToString(),
                    EventType = l.EventType,
                    FromStatus = l.FromStatus,
                    ToStatus = l.ToStatus,
                    FromPriority = l.FromPriority,
                    ToPriority = l.ToPriority,
                    FieldName = l.FieldName,
                    OldValue = l.OldValue,
                    NewValue = l.NewValue,
                    Note = l.Note,
                    CreatedAt = l.CreatedAt
                })
                .ToList()
        };
    }
}
