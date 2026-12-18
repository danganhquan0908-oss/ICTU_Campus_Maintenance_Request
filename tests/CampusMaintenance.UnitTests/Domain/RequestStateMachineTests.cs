using CampusMaintenance.Domain.Entities;
using CampusMaintenance.Domain.Enums;
using CampusMaintenance.Domain.Exceptions;
using FluentAssertions;
using Xunit;

namespace CampusMaintenance.UnitTests.Domain;

public sealed class RequestStateMachineTests
{
    private static MaintenanceRequest CreateReceived() => new()
    {
        Id = 1,
        TicketCode = "CMR-20261218-C2-201-ABCD",
        RoomId = 1,
        CategoryId = 1,
        ReporterId = 10,
        ReporterContact = "student@ms.ictu.edu.vn",
        Description = "Quạt trần phòng C2-201 không quay.",
        Status = RequestStatus.Received
    };

    [Fact]
    public void FullLifecycle_WithClarificationAndCoordinatorRework_SucceedsAndAppendsLogs()
    {
        var req = CreateReceived();

        req.RequestInformation(coordinatorId: 20, "Quạt ở dãy nào trong phòng 201?");
        req.Status.Should().Be(RequestStatus.NeedsInformation);

        req.ProvideInformation(studentId: 10, "Quạt trần số 2 dãy giữa.");
        req.Status.Should().Be(RequestStatus.Received);

        req.Assign(coordinatorId: 20, teamId: 1, teamName: "Tổ Điện", priority: PriorityLevel.Urgent, technicianId: null, accessNote: "Trống tiết 3-4", note: "Giao gấp");
        req.Status.Should().Be(RequestStatus.Assigned);
        req.FinalPriority.Should().Be(PriorityLevel.Urgent);
        req.AssignedTeamId.Should().Be(1);

        req.StartWork(technicianId: 30, "Đang kiểm tra tụ quạt");
        req.Status.Should().Be(RequestStatus.InProgress);
        req.AssignedTechnicianId.Should().Be(30);

        req.AddProgressNote(actorId: 30, "Cần thay tụ 2uF");
        req.Status.Should().Be(RequestStatus.InProgress);

        req.MarkResolved(actorId: 30, "Đã thay tụ khởi động quạt trần số 2.");
        req.Status.Should().Be(RequestStatus.Resolved);
        req.ResolvedAt.Should().NotBeNull();

        // Coordinator returns for rework
        req.ReturnToInProgress(coordinatorId: 20, "Cần bổ sung ảnh kiểm tra sau sửa.");
        req.Status.Should().Be(RequestStatus.InProgress);
        req.ResolvedAt.Should().BeNull();

        req.MarkResolved(actorId: 30, "Đã kiểm tra lại tốc độ gió và chụp ảnh minh chứng.");
        req.Status.Should().Be(RequestStatus.Resolved);

        // CR-02: Coordinator verifies & closes without requiring student sign-off
        req.Close(coordinatorId: 20, "Đã xác minh kết quả sửa chữa.");
        req.Status.Should().Be(RequestStatus.Closed);
        req.ClosedAt.Should().NotBeNull();
        req.ClosedByCoordinatorId.Should().Be(20);

        req.StatusLogs.Should().HaveCount(9);
        req.StatusLogs.Select(l => l.EventType).Should().ContainInOrder(
            "REQUEST_INFO", "CLARIFICATION_PROVIDED", "ASSIGNED",
            "WORK_STARTED", "PROGRESS_NOTE", "RESOLVED",
            "REOPENED_BY_COORDINATOR", "RESOLVED", "CLOSED");
    }

    [Fact]
    public void InvalidTransitions_AreBlockedByStateGuards()
    {
        var req = CreateReceived();

        // Cannot skip directly from Received to InProgress, Resolved, or Closed
        req.Invoking(r => r.StartWork(30)).Should().Throw<CampusMaintenanceDomainException>();
        req.Invoking(r => r.MarkResolved(30, "Fixed it already")).Should().Throw<CampusMaintenanceDomainException>();
        req.Invoking(r => r.Close(20)).Should().Throw<CampusMaintenanceDomainException>();

        // R03: Cannot assign without valid team
        req.Invoking(r => r.Assign(20, 0, "", PriorityLevel.Routine, null, null, null))
            .Should().Throw<CampusMaintenanceDomainException>();

        // Terminal state Closed blocks all further mutations
        req.Assign(20, 1, "Tổ Điện", PriorityLevel.Routine, 30, null, null);
        req.StartWork(30);
        req.MarkResolved(30, "Đã sửa xong quạt.");
        req.Close(20);

        req.Invoking(r => r.ReturnToInProgress(20, "Muốn mở lại")).Should().Throw<CampusMaintenanceDomainException>();
        req.Invoking(r => r.Cancel(20, "Hủy phiếu đã đóng")).Should().Throw<CampusMaintenanceDomainException>();
    }

    [Fact]
    public void CancelAsDuplicate_LinksOriginalTicketAndClosesTerminal()
    {
        var req = CreateReceived();
        req.Cancel(coordinatorId: 20, reason: "Trùng phiếu đã tiếp nhận", duplicateOfRequestId: 99, duplicateOfTicketCode: "CMR-20261218-C2-201-0001");

        req.Status.Should().Be(RequestStatus.Cancelled);
        req.DuplicateOfRequestId.Should().Be(99);
        req.StatusLogs.Last().EventType.Should().Be("CANCELLED_DUPLICATE");
        req.Invoking(r => r.Assign(20, 1, "Tổ Điện", PriorityLevel.Routine, null, null, null))
            .Should().Throw<CampusMaintenanceDomainException>();
    }
}
