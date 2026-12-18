using CampusMaintenance.Application.DTOs.Requests;
using CampusMaintenance.Application.Services;
using CampusMaintenance.Domain.Entities;
using CampusMaintenance.Domain.Enums;
using CampusMaintenance.Domain.Exceptions;
using CampusMaintenance.Infrastructure.Data;
using CampusMaintenance.Infrastructure.Services;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CampusMaintenance.UnitTests.Application;

public sealed class MaintenanceRequestServiceTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private CampusMaintenanceDbContext _db = null!;
    private EmergencyGuardrailService _guardrail = null!;
    private MaintenanceRequestService _service = null!;

    private User _studentA = null!;
    private User _coordinator = null!;
    private User _techElec = null!;
    private User _techAv = null!;
    private Room _room201 = null!;
    private EquipmentCategory _catElec = null!;
    private MaintenanceTeam _teamElec = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<CampusMaintenanceDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new CampusMaintenanceDbContext(options);
        await _db.Database.EnsureCreatedAsync();

        var hasher = new PasswordHasher();
        var b = new Building { Code = "C2", Name = "Giảng đường C2", IsActive = true };
        _room201 = new Room { Building = b, RoomNumber = "201", Floor = 2, QrToken = "QR-C2-201", IsActive = true };
        _catElec = new EquipmentCategory { Code = "ELECTRICAL", Name = "Điện / Quạt", NameEn = "Electrical", IsActive = true };
        _teamElec = new MaintenanceTeam { Code = "TEAM-ELEC", Name = "Tổ Điện", NameEn = "Electrical Team", IsActive = true };
        var teamAv = new MaintenanceTeam { Code = "TEAM-AV", Name = "Tổ AV", NameEn = "AV Team", IsActive = true };

        _db.Buildings.Add(b);
        _db.Rooms.Add(_room201);
        _db.EquipmentCategories.Add(_catElec);
        _db.MaintenanceTeams.AddRange(_teamElec, teamAv);
        _db.EmergencyKeywords.AddRange(
            new EmergencyKeyword { Keyword = "chập điện", IsNegativeMatch = false, IsActive = true },
            new EmergencyKeyword { Keyword = "cháy", IsNegativeMatch = false, IsActive = true },
            new EmergencyKeyword { Keyword = "cháy bóng đèn", IsNegativeMatch = true, IsActive = true });
        await _db.SaveChangesAsync();

        _studentA = new User { AccountCode = "SV001", FullName = "Student A", Email = "sv001@ms.ictu.edu.vn", PasswordHash = hasher.HashPassword("Campus@2026!"), Role = UserRole.Student, Status = UserStatus.Active };
        _coordinator = new User { AccountCode = "COORD01", FullName = "Coordinator", PasswordHash = hasher.HashPassword("Campus@2026!"), Role = UserRole.Coordinator, Status = UserStatus.Active };
        _techElec = new User { AccountCode = "TECH01", FullName = "Tech Elec", PasswordHash = hasher.HashPassword("Campus@2026!"), Role = UserRole.Technician, Status = UserStatus.Active, MaintenanceTeamId = _teamElec.Id };
        _techAv = new User { AccountCode = "TECH02", FullName = "Tech AV", PasswordHash = hasher.HashPassword("Campus@2026!"), Role = UserRole.Technician, Status = UserStatus.Active, MaintenanceTeamId = teamAv.Id };

        _db.Users.AddRange(_studentA, _coordinator, _techElec, _techAv);
        await _db.SaveChangesAsync();

        _guardrail = new EmergencyGuardrailService(_db, "0208-3846-999");
        _service = new MaintenanceRequestService(_db, _guardrail);
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task EmergencyGuardrail_FlagsHazard_ButExcludesBurntBulbContext()
    {
        var hazard = await _guardrail.EvaluateAsync("Quạt trần có mùi khét và chập điện.");
        hazard.IsPotentialEmergency.Should().BeTrue();
        hazard.MatchedKeywords.Should().Contain("chập điện");
        hazard.EmergencyHotline.Should().Be("0208-3846-999");

        var routineBulb = await _guardrail.EvaluateAsync("Phòng 201 bị cháy bóng đèn dãy cửa sổ.");
        routineBulb.IsPotentialEmergency.Should().BeFalse();
        routineBulb.MatchedKeywords.Should().BeEmpty();
    }

    [Fact]
    public async Task T01_CreateRequest_RequiresRoom_EnforcesSoftGate_AndLeavesPriorityUnset()
    {
        // Missing room -> rejected, 0 records
        var badDto = new CreateMaintenanceRequestDto { RoomId = null, CategoryId = _catElec.Id, Description = "Quạt không quay" };
        await _service.Invoking(s => s.CreateRequestAsync(_studentA.Id, badDto, []))
            .Should().ThrowAsync<CampusMaintenanceDomainException>();
        (await _db.MaintenanceRequests.CountAsync()).Should().Be(0);

        // Emergency hazard without acknowledgement -> blocked with EmergencyGuardrailException
        var hazardDto = new CreateMaintenanceRequestDto { QrToken = "QR-C2-201", CategoryId = _catElec.Id, Description = "Ổ cắm chập điện bốc khói", EmergencyAcknowledged = false };
        await _service.Invoking(s => s.CreateRequestAsync(_studentA.Id, hazardDto, []))
            .Should().ThrowAsync<EmergencyGuardrailException>();

        // Valid QR submit -> 1 record created with Status=Received & FinalPriority=null (R03)
        var validDto = new CreateMaintenanceRequestDto { QrToken = "QR-C2-201", CategoryId = _catElec.Id, Description = "Quạt trần số 2 không quay" };
        var created = await _service.CreateRequestAsync(_studentA.Id, validDto, []);
        created.Status.Should().Be(RequestStatus.Received);
        created.FinalPriority.Should().BeNull();
        created.TicketCode.Should().Contain("C2-201");
        created.StatusLogs.Should().HaveCount(1);
    }

    [Fact]
    public async Task T03_T05_T06_T08_TeamIsolation_AuditImmutability_AndConcurrency()
    {
        var req = await _service.CreateRequestAsync(_studentA.Id, new CreateMaintenanceRequestDto
        {
            RoomId = _room201.Id,
            CategoryId = _catElec.Id,
            Description = "Đèn hành lang nhấp nháy liên tục."
        }, []);

        var initialRowVersion = Convert.ToBase64String(req.RowVersion);

        // R03: Missing priority rejected
        await _service.Invoking(s => s.AssignAsync(req, _coordinator.Id, new AssignRequestDto
        {
            TeamId = _teamElec.Id,
            Priority = null,
            RowVersion = initialRowVersion
        })).Should().ThrowAsync<CampusMaintenanceDomainException>();

        // Valid assign
        await _service.AssignAsync(req, _coordinator.Id, new AssignRequestDto
        {
            TeamId = _teamElec.Id,
            Priority = PriorityLevel.Routine,
            RowVersion = initialRowVersion
        });

        // T08: Stale RowVersion rejected
        await _service.Invoking(s => s.StartWorkAsync(req, _techElec, new StartWorkDto { RowVersion = initialRowVersion }))
            .Should().ThrowAsync<ConcurrencyConflictException>();

        // T05: Technician from another team (AV) denied access
        await _service.Invoking(s => s.StartWorkAsync(req, _techAv, new StartWorkDto { RowVersion = Convert.ToBase64String(req.RowVersion) }))
            .Should().ThrowAsync<UnauthorizedAccessException>();

        // T06: Direct modification of RequestStatusLog blocked at DbContext boundary
        var log = await _db.RequestStatusLogs.FirstAsync();
        log.Note = "Tampered audit note";
        await _db.Invoking(d => d.SaveChangesAsync())
            .Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*append-only*");
    }
}
