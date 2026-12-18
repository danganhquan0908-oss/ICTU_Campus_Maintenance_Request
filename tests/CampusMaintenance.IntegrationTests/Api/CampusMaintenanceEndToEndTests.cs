using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CampusMaintenance.Application.DTOs.Auth;
using CampusMaintenance.Application.DTOs.Catalogs;
using CampusMaintenance.Application.DTOs.Common;
using CampusMaintenance.Application.DTOs.Requests;
using CampusMaintenance.Domain.Enums;
using CampusMaintenance.Infrastructure.Data;
using CampusMaintenance.IntegrationTests.Infrastructure;
using FluentAssertions;
using Xunit;

namespace CampusMaintenance.IntegrationTests.Api;

public sealed class CampusMaintenanceEndToEndTests(CampusMaintenanceApiFactory factory)
    : IClassFixture<CampusMaintenanceApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly byte[] TinyValidPng =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
        0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4,
        0x89, 0x00, 0x00, 0x00, 0x0A, 0x49, 0x44, 0x41,
        0x54, 0x78, 0x9C, 0x63, 0x00, 0x01, 0x00, 0x00,
        0x05, 0x00, 0x01, 0x0D, 0x0A, 0x2D, 0xB4, 0x00,
        0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE,
        0x42, 0x60, 0x82
    ];

    private async Task<(HttpClient Client, LoginResponse Session)> LoginAsAsync(string accountCode, string password = DbInitializer.DemoPassword)
    {
        var client = factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            AccountCode = accountCode,
            Password = password
        });
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await res.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>(JsonOptions);
        body!.Success.Should().BeTrue();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.Data!.Token);
        return (client, body.Data);
    }

    [Fact]
    public async Task T01_T02_T03_T04_T05_T06_T07_T08_FullPrdVerificationSuite()
    {
        var (studentA, _) = await LoginAsAsync("SV2026001");
        var (studentB, _) = await LoginAsAsync("SV2026002");
        var (coordinator, _) = await LoginAsAsync("COORD01");
        var (techElec, _) = await LoginAsAsync("TECH-ELEC-01");
        var (techAv, _) = await LoginAsAsync("TECH-AV-01");

        // Load catalog IDs & verify ICTU lecture halls C2 (3F), C3 (5F), C4 (4F), C5 (5F), C6 (7F)
        var buildingsRes = await studentA.GetFromJsonAsync<ApiResponse<List<BuildingDto>>>("/api/catalogs/buildings", JsonOptions);
        buildingsRes!.Data!.Select(b => b.Code).Should().BeEquivalentTo(["C2", "C3", "C4", "C5", "C6"]);

        var allRoomsRes = await studentA.GetFromJsonAsync<ApiResponse<List<RoomDto>>>("/api/catalogs/rooms", JsonOptions);
        allRoomsRes!.Data!.Where(r => r.BuildingCode == "C2").Max(r => r.Floor).Should().Be(3);
        allRoomsRes.Data!.Where(r => r.BuildingCode == "C3").Max(r => r.Floor).Should().Be(5);
        allRoomsRes.Data!.Where(r => r.BuildingCode == "C4").Max(r => r.Floor).Should().Be(4);
        allRoomsRes.Data!.Where(r => r.BuildingCode == "C6").Max(r => r.Floor).Should().Be(7);

        var roomsRes = await studentA.GetFromJsonAsync<ApiResponse<List<RoomDto>>>("/api/catalogs/rooms?qrToken=QR-C2-201", JsonOptions);
        var room201 = roomsRes!.Data!.Single();
        var catsRes = await studentA.GetFromJsonAsync<ApiResponse<List<EquipmentCategoryDto>>>("/api/catalogs/categories", JsonOptions);
        var elecCat = catsRes!.Data!.First(c => c.Code == "ELECTRICAL");
        var teamsRes = await coordinator.GetFromJsonAsync<ApiResponse<List<MaintenanceTeamDto>>>("/api/catalogs/teams", JsonOptions);
        var teamElec = teamsRes!.Data!.First(t => t.Code == "TEAM-ELEC");

        // --- T01 (R01): Missing Room rejected ---
        using (var badForm = new MultipartFormDataContent())
        {
            badForm.Add(new StringContent(elecCat.Id.ToString()), "categoryId");
            badForm.Add(new StringContent("Quạt không quay ở giảng đường"), "description");
            var badRes = await studentA.PostAsync("/api/requests", badForm);
            badRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        // --- FR-04: Emergency soft-gate blocks unacknowledged hazard, allows burnt bulb ---
        using (var hazardForm = new MultipartFormDataContent())
        {
            hazardForm.Add(new StringContent(room201.Id.ToString()), "roomId");
            hazardForm.Add(new StringContent(elecCat.Id.ToString()), "categoryId");
            hazardForm.Add(new StringContent("Ổ cắm gần bảng bị chập điện bốc khói"), "description");
            var hazardRes = await studentA.PostAsync("/api/requests", hazardForm);
            hazardRes.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        }

        using (var bulbForm = new MultipartFormDataContent())
        {
            bulbForm.Add(new StringContent(room201.Id.ToString()), "roomId");
            bulbForm.Add(new StringContent(elecCat.Id.ToString()), "categoryId");
            bulbForm.Add(new StringContent("Phòng 201 bị cháy bóng đèn dãy bên trái"), "description");
            var bulbRes = await studentA.PostAsync("/api/requests", bulbForm);
            bulbRes.StatusCode.Should().Be(HttpStatusCode.Created);
        }

        // --- T01 + T02: Valid QR submission with photo creates unique ID & Received status ---
        MaintenanceRequestDto ticket;
        using (var validForm = new MultipartFormDataContent())
        {
            validForm.Add(new StringContent("QR-C2-201"), "qrToken");
            validForm.Add(new StringContent(elecCat.Id.ToString()), "categoryId");
            validForm.Add(new StringContent("Quạt trần dãy giữa phòng C2-201 dừng hẳn."), "description");
            var photo = new ByteArrayContent(TinyValidPng);
            photo.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            validForm.Add(photo, "attachments", "fan.png");

            var createRes = await studentA.PostAsync("/api/requests", validForm);
            createRes.StatusCode.Should().Be(HttpStatusCode.Created);
            var createdBody = await createRes.Content.ReadFromJsonAsync<ApiResponse<MaintenanceRequestDto>>(JsonOptions);
            ticket = createdBody!.Data!;
        }

        ticket.Status.Should().Be(RequestStatus.Received);
        ticket.FinalPriority.Should().BeNull();
        ticket.Attachments.Should().HaveCount(1);
        var originalCode = ticket.TicketCode;
        var attId = ticket.Attachments[0].Id;

        // --- T05 (R05): Student B cannot view Student A's ticket or photo, nor assign/close ---
        (await studentB.GetAsync($"/api/requests/{ticket.Id}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await studentB.GetAsync($"/api/requests/{ticket.Id}/attachments/{attId}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await studentA.PostAsJsonAsync($"/api/requests/{ticket.Id}/assign", new AssignRequestDto
        {
            TeamId = teamElec.Id,
            Priority = PriorityLevel.Urgent,
            RowVersion = ticket.RowVersion
        })).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // --- FR-05: Privacy-safe duplicate hint returns count without leaking PII ---
        var hintRes = await studentB.GetFromJsonAsync<ApiResponse<DuplicateHintDto>>(
            $"/api/requests/duplicate-hint?roomId={room201.Id}&categoryId={elecCat.Id}", JsonOptions);
        hintRes!.Data!.HasOpenRequests.Should().BeTrue();
        hintRes.Data.OpenCount.Should().BeGreaterThanOrEqualTo(1);

        // --- T07: Clarification loop (Received -> NeedsInformation -> Received) ---
        var reqInfoRes = await coordinator.PostAsJsonAsync($"/api/requests/{ticket.Id}/request-info", new RequestInformationDto
        {
            Question = "Quạt số mấy từ cửa ra vào?",
            RowVersion = ticket.RowVersion
        });
        reqInfoRes.StatusCode.Should().Be(HttpStatusCode.OK);
        ticket = (await reqInfoRes.Content.ReadFromJsonAsync<ApiResponse<MaintenanceRequestDto>>(JsonOptions))!.Data!;
        ticket.Status.Should().Be(RequestStatus.NeedsInformation);

        using (var clarifyForm = new MultipartFormDataContent())
        {
            clarifyForm.Add(new StringContent("Quạt số 2 ngay phía trên bàn giáo viên."), "clarification");
            clarifyForm.Add(new StringContent(ticket.RowVersion), "rowVersion");
            var clarifyRes = await studentA.PostAsync($"/api/requests/{ticket.Id}/clarify", clarifyForm);
            clarifyRes.StatusCode.Should().Be(HttpStatusCode.OK);
            ticket = (await clarifyRes.Content.ReadFromJsonAsync<ApiResponse<MaintenanceRequestDto>>(JsonOptions))!.Data!;
        }
        ticket.Status.Should().Be(RequestStatus.Received);
        ticket.TicketCode.Should().Be(originalCode);

        // --- T03 (R03): Missing priority blocked, valid Team+Priority succeeds ---
        (await coordinator.PostAsJsonAsync($"/api/requests/{ticket.Id}/assign", new AssignRequestDto
        {
            TeamId = teamElec.Id,
            Priority = null,
            RowVersion = ticket.RowVersion
        })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var staleRowVersion = ticket.RowVersion;
        var assignRes = await coordinator.PostAsJsonAsync($"/api/requests/{ticket.Id}/assign", new AssignRequestDto
        {
            TeamId = teamElec.Id,
            Priority = PriorityLevel.Urgent,
            AccessNote = "Phòng trống 11h30-13h",
            RowVersion = ticket.RowVersion
        });
        assignRes.StatusCode.Should().Be(HttpStatusCode.OK);
        ticket = (await assignRes.Content.ReadFromJsonAsync<ApiResponse<MaintenanceRequestDto>>(JsonOptions))!.Data!;
        ticket.Status.Should().Be(RequestStatus.Assigned);

        // --- T08: Stale RowVersion yields 409 Conflict ---
        (await coordinator.PutAsJsonAsync($"/api/requests/{ticket.Id}/assignment", new ReassignRequestDto
        {
            TeamId = teamElec.Id,
            Priority = PriorityLevel.Routine,
            Reason = "Test stale version",
            RowVersion = staleRowVersion
        })).StatusCode.Should().Be(HttpStatusCode.Conflict);

        // --- T05: Wrong-team Technician (AV) gets 403 Forbidden ---
        (await techAv.GetAsync($"/api/requests/{ticket.Id}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await techAv.PostAsJsonAsync($"/api/requests/{ticket.Id}/start", new StartWorkDto { RowVersion = ticket.RowVersion }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // --- T04 (CR-02): Assigned Team Tech starts work -> resolves with after-repair photo -> Coordinator verifies & closes ---
        var startRes = await techElec.PostAsJsonAsync($"/api/requests/{ticket.Id}/start", new StartWorkDto
        {
            Note = "Đã lên phòng C2-201 kiểm tra.",
            RowVersion = ticket.RowVersion
        });
        startRes.StatusCode.Should().Be(HttpStatusCode.OK);
        ticket = (await startRes.Content.ReadFromJsonAsync<ApiResponse<MaintenanceRequestDto>>(JsonOptions))!.Data!;
        ticket.Status.Should().Be(RequestStatus.InProgress);

        using (var resolveForm = new MultipartFormDataContent())
        {
            resolveForm.Add(new StringContent("Đã thay tụ quạt trần và chạy thử ổn định 10 phút."), "resolutionNote");
            resolveForm.Add(new StringContent(ticket.RowVersion), "rowVersion");
            var afterPhoto = new ByteArrayContent(TinyValidPng);
            afterPhoto.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            resolveForm.Add(afterPhoto, "attachments", "fixed.png");

            var resolveRes = await techElec.PostAsync($"/api/requests/{ticket.Id}/resolve", resolveForm);
            resolveRes.StatusCode.Should().Be(HttpStatusCode.OK);
            ticket = (await resolveRes.Content.ReadFromJsonAsync<ApiResponse<MaintenanceRequestDto>>(JsonOptions))!.Data!;
        }
        ticket.Status.Should().Be(RequestStatus.Resolved);
        ticket.Attachments.Should().Contain(a => a.Stage == AttachmentStage.AfterRepair);

        // Coordinator verifies & closes without student sign-off (CR-02)
        var closeRes = await coordinator.PostAsJsonAsync($"/api/requests/{ticket.Id}/close", new CloseRequestDto
        {
            ClosureReason = "Đã kiểm tra ảnh sau sửa, xác nhận đóng phiếu.",
            RowVersion = ticket.RowVersion
        });
        closeRes.StatusCode.Should().Be(HttpStatusCode.OK);
        ticket = (await closeRes.Content.ReadFromJsonAsync<ApiResponse<MaintenanceRequestDto>>(JsonOptions))!.Data!;
        ticket.Status.Should().Be(RequestStatus.Closed);

        // --- T02 + T06: Student reopens ticket -> same ID, Closed status, complete immutable audit trail ---
        var reopened = await studentA.GetFromJsonAsync<ApiResponse<MaintenanceRequestDto>>($"/api/requests/{ticket.Id}", JsonOptions);
        reopened!.Data!.TicketCode.Should().Be(originalCode);
        reopened.Data.Status.Should().Be(RequestStatus.Closed);
        reopened.Data.StatusLogs.Select(l => l.EventType).Should().ContainInOrder(
            "CREATED", "REQUEST_INFO", "CLARIFICATION_PROVIDED", "ASSIGNED", "WORK_STARTED", "RESOLVED", "CLOSED");

        // --- Scope boundary verification: DormFix out-of-scope KTX routes do not exist ---
        (await coordinator.GetAsync("/api/sos")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await coordinator.GetAsync("/api/parking")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await coordinator.GetAsync("/api/utilities")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await coordinator.GetAsync("/api/residents")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await coordinator.GetAsync("/api/notices")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task StudentSelfRegistration_WorksWithoutDormResidency_AndLocksRoleToStudent()
    {
        var client = factory.CreateClient();
        var code = $"DTC{Random.Shared.Next(100000, 999999)}";
        var res = await client.PostAsJsonAsync("/api/auth/register", new RegisterStudentRequest
        {
            AccountCode = code,
            FullName = "Nguyễn Đăng Ký Mới",
            Email = $"{code.ToLowerInvariant()}@ms.ictu.edu.vn",
            Password = "NewStudent@2026!"
        });
        res.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await res.Content.ReadFromJsonAsync<ApiResponse<LoginResponse>>(JsonOptions);
        body!.Data!.Role.Should().Be(UserRole.Student);
        body.Data.Token.Should().NotBeNullOrWhiteSpace();
    }
}
