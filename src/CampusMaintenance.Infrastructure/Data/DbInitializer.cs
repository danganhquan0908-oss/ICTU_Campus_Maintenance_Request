using CampusMaintenance.Application.Interfaces;
using CampusMaintenance.Domain.Entities;
using CampusMaintenance.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CampusMaintenance.Infrastructure.Data;

/// <summary>
/// Seeds ICTU academic reference catalogs (buildings, rooms with QR tokens, equipment categories,
/// maintenance teams, emergency guardrail keywords) and Development demo accounts/requests.
/// </summary>
public static class DbInitializer
{
    public const string DemoPassword = "Campus@2026!";

    public static async Task SeedAsync(
        CampusMaintenanceDbContext context,
        IPasswordHasher passwordHasher,
        IConfiguration configuration,
        ILogger? logger = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(passwordHasher);
        ArgumentNullException.ThrowIfNull(configuration);

        await SeedBuildingsAndRoomsAsync(context, cancellationToken);
        await SeedCategoriesAsync(context, cancellationToken);
        await SeedTeamsAsync(context, cancellationToken);
        await SeedEmergencyKeywordsAsync(context, cancellationToken);
        await SeedBootstrapAccountsAsync(context, passwordHasher, configuration, logger, cancellationToken);

        var enableDemoData = configuration.GetValue<bool>("Seed:EnableDemoData");
        if (enableDemoData)
        {
            await SeedDemoAccountsAndSampleRequestsAsync(context, passwordHasher, logger, cancellationToken);
        }
    }

    private static async Task SeedBuildingsAndRoomsAsync(CampusMaintenanceDbContext context, CancellationToken ct)
    {
        // Deactivate (or remove if unreferenced) legacy C1 building from earlier dev databases:
        // ICTU lecture-hall buildings are C2 (3 floors), C3 (5 floors), C4 (4 floors), C5 (5 floors), C6 (7 floors).
        var legacyC1 = await context.Buildings
            .Include(b => b.Rooms)
            .FirstOrDefaultAsync(b => b.Code == "C1", ct);
        if (legacyC1 is not null)
        {
            var c1RoomIds = legacyC1.Rooms.Select(r => r.Id).ToList();
            var hasRequests = c1RoomIds.Count > 0
                && await context.MaintenanceRequests.AnyAsync(r => c1RoomIds.Contains(r.RoomId), ct);

            if (!hasRequests)
            {
                context.Rooms.RemoveRange(legacyC1.Rooms);
                context.Buildings.Remove(legacyC1);
            }
            else
            {
                legacyC1.IsActive = false;
                foreach (var r in legacyC1.Rooms) r.IsActive = false;
            }
            await context.SaveChangesAsync(ct);
        }

        var specs = new (string Code, string Name, string Description, int Floors, int LectureFloor, int? LabFloor)[]
        {
            ("C2", "Giảng đường C2", "Khu giảng đường C2 (3 tầng)", 3, 3, null),
            ("C3", "Giảng đường C3", "Khu giảng đường C3 (5 tầng)", 5, 5, null),
            ("C4", "Giảng đường C4", "Khu giảng đường C4 (4 tầng)", 4, 4, 3),
            ("C5", "Giảng đường C5", "Khu giảng đường C5 (5 tầng)", 5, 5, 3),
            ("C6", "Giảng đường C6", "Khu giảng đường C6 (7 tầng)", 7, 7, 4)
        };

        foreach (var spec in specs)
        {
            var building = await context.Buildings
                .Include(b => b.Rooms)
                .FirstOrDefaultAsync(b => b.Code == spec.Code, ct);

            if (building is null)
            {
                building = new Building
                {
                    Code = spec.Code,
                    Name = spec.Name,
                    Description = spec.Description,
                    IsActive = true
                };
                await context.Buildings.AddAsync(building, ct);
                await context.SaveChangesAsync(ct);
            }
            else
            {
                building.Name = spec.Name;
                building.Description = spec.Description;
                building.IsActive = true;
            }

            var existingRoomNums = building.Rooms
                .Select(r => r.RoomNumber.ToUpperInvariant())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            for (var floor = 1; floor <= spec.Floors; floor++)
            {
                for (var idx = 1; idx <= 2; idx++)
                {
                    var roomNumber = $"{floor}0{idx}";
                    if (existingRoomNums.Contains(roomNumber)) continue;

                    var roomType = floor == spec.LectureFloor && idx == 1
                        ? RoomType.LectureHall
                        : spec.LabFloor.HasValue && floor == spec.LabFloor.Value
                            ? RoomType.Laboratory
                            : RoomType.Classroom;

                    building.Rooms.Add(new Room
                    {
                        BuildingId = building.Id,
                        RoomNumber = roomNumber,
                        Floor = floor,
                        RoomType = roomType,
                        QrToken = $"QR-{spec.Code}-{roomNumber}",
                        IsActive = true
                    });
                }
            }

            await context.SaveChangesAsync(ct);
        }
    }

    private static async Task SeedCategoriesAsync(CampusMaintenanceDbContext context, CancellationToken ct)
    {
        if (await context.EquipmentCategories.AnyAsync(ct)) return;

        var categories = new List<EquipmentCategory>
        {
            new() { Code = "ELECTRICAL", Name = "Điện / Quạt / Chiếu sáng", NameEn = "Electrical / Fans / Lighting", IsActive = true },
            new() { Code = "PROJECTOR_AV", Name = "Máy chiếu / Âm thanh", NameEn = "Projector / Audio-Visual", IsActive = true },
            new() { Code = "NETWORK", Name = "Mạng / Wi-Fi / Ổ cắm LAN", NameEn = "Network / Wi-Fi", IsActive = true },
            new() { Code = "HVAC", Name = "Điều hòa không khí", NameEn = "Air Conditioning (HVAC)", IsActive = true },
            new() { Code = "FURNITURE", Name = "Bàn ghế / Bảng viết / Nội thất", NameEn = "Furniture & Whiteboard", IsActive = true },
            new() { Code = "INFRA", Name = "Cửa / Cửa sổ / Hạ tầng phòng", NameEn = "Doors / Windows / Room Structure", IsActive = true },
            new() { Code = "OTHER", Name = "Khác", NameEn = "Other", IsActive = true }
        };

        await context.EquipmentCategories.AddRangeAsync(categories, ct);
        await context.SaveChangesAsync(ct);
    }

    private static async Task SeedTeamsAsync(CampusMaintenanceDbContext context, CancellationToken ct)
    {
        if (await context.MaintenanceTeams.AnyAsync(ct)) return;

        var teams = new List<MaintenanceTeam>
        {
            new() { Code = "TEAM-ELEC", Name = "Tổ Điện – Quạt – Chiếu sáng", NameEn = "Electrical & Lighting Team", Description = "Xử lý quạt trần, đèn chiếu sáng, công tắc, ổ điện phòng học", IsActive = true },
            new() { Code = "TEAM-AV", Name = "Tổ Thiết bị Giảng đường (AV)", NameEn = "Classroom AV & Projector Team", Description = "Xử lý máy chiếu, màn chiếu, micro, loa giảng đường", IsActive = true },
            new() { Code = "TEAM-NET", Name = "Tổ Mạng & CNTT", NameEn = "Campus Network & IT Team", Description = "Xử lý Wi-Fi giảng đường, dây mạng, thiết bị phòng máy", IsActive = true },
            new() { Code = "TEAM-INFRA", Name = "Tổ Nội thất & Hạ tầng", NameEn = "Furniture & Infrastructure Team", Description = "Xử lý bàn ghế, bảng viết, cửa ra vào, điều hòa", IsActive = true }
        };

        await context.MaintenanceTeams.AddRangeAsync(teams, ct);
        await context.SaveChangesAsync(ct);
    }

    private static async Task SeedEmergencyKeywordsAsync(CampusMaintenanceDbContext context, CancellationToken ct)
    {
        if (await context.EmergencyKeywords.AnyAsync(ct)) return;

        var keywords = new List<EmergencyKeyword>
        {
            // Positive life-safety hazard triggers -> Soft-gate redirect to ICTU Emergency Hotline
            new() { Keyword = "chập điện", IsNegativeMatch = false, IsActive = true },
            new() { Keyword = "bốc khói", IsNegativeMatch = false, IsActive = true },
            new() { Keyword = "khói độc", IsNegativeMatch = false, IsActive = true },
            new() { Keyword = "rò điện", IsNegativeMatch = false, IsActive = true },
            new() { Keyword = "giật điện", IsNegativeMatch = false, IsActive = true },
            new() { Keyword = "cháy nổ", IsNegativeMatch = false, IsActive = true },
            new() { Keyword = "hỏa hoạn", IsNegativeMatch = false, IsActive = true },
            new() { Keyword = "sập trần", IsNegativeMatch = false, IsActive = true },
            new() { Keyword = "rò khí gas", IsNegativeMatch = false, IsActive = true },
            new() { Keyword = "khẩn cấp", IsNegativeMatch = false, IsActive = true },
            new() { Keyword = "fire", IsNegativeMatch = false, IsActive = true },
            new() { Keyword = "smoke", IsNegativeMatch = false, IsActive = true },
            new() { Keyword = "sparking", IsNegativeMatch = false, IsActive = true },
            new() { Keyword = "electric shock", IsNegativeMatch = false, IsActive = true },
            new() { Keyword = "gas leak", IsNegativeMatch = false, IsActive = true },

            // Negative contextual exclusions -> Do NOT false-trigger routine bulb replacements
            new() { Keyword = "cháy bóng đèn", IsNegativeMatch = true, IsActive = true },
            new() { Keyword = "cháy đèn", IsNegativeMatch = true, IsActive = true },
            new() { Keyword = "bóng đèn cháy", IsNegativeMatch = true, IsActive = true },
            new() { Keyword = "đèn bị cháy", IsNegativeMatch = true, IsActive = true },
            new() { Keyword = "burnt bulb", IsNegativeMatch = true, IsActive = true }
        };

        await context.EmergencyKeywords.AddRangeAsync(keywords, ct);
        await context.SaveChangesAsync(ct);
    }

    private static async Task SeedBootstrapAccountsAsync(
        CampusMaintenanceDbContext context,
        IPasswordHasher passwordHasher,
        IConfiguration configuration,
        ILogger? logger,
        CancellationToken ct)
    {
        var adminCode = configuration["Bootstrap:AdminLoginCode"]?.Trim();
        var adminPassword = configuration["Bootstrap:AdminPassword"];
        if (!string.IsNullOrWhiteSpace(adminCode) && !string.IsNullOrWhiteSpace(adminPassword)
            && !await context.Users.AnyAsync(u => u.AccountCode.ToLower() == adminCode.ToLower(), ct))
        {
            await context.Users.AddAsync(new User
            {
                AccountCode = adminCode,
                FullName = configuration["Bootstrap:AdminFullName"]?.Trim() ?? "System Administrator",
                Email = configuration["Bootstrap:AdminEmail"]?.Trim(),
                PasswordHash = passwordHasher.HashPassword(adminPassword),
                Role = UserRole.SuperAdmin,
                Status = UserStatus.Active,
                MustChangePassword = true,
                SecurityStamp = Guid.NewGuid().ToString("N"),
                CreatedAt = DateTime.UtcNow
            }, ct);
            await context.SaveChangesAsync(ct);
            logger?.LogInformation("Provisioned bootstrap SuperAdmin account {Code}.", adminCode);
        }

        var coordCode = configuration["Bootstrap:CoordinatorLoginCode"]?.Trim();
        var coordPassword = configuration["Bootstrap:CoordinatorPassword"];
        if (!string.IsNullOrWhiteSpace(coordCode) && !string.IsNullOrWhiteSpace(coordPassword)
            && !await context.Users.AnyAsync(u => u.AccountCode.ToLower() == coordCode.ToLower(), ct))
        {
            await context.Users.AddAsync(new User
            {
                AccountCode = coordCode,
                FullName = configuration["Bootstrap:CoordinatorFullName"]?.Trim() ?? "Facilities Coordinator",
                Email = configuration["Bootstrap:CoordinatorEmail"]?.Trim(),
                PasswordHash = passwordHasher.HashPassword(coordPassword),
                Role = UserRole.Coordinator,
                Status = UserStatus.Active,
                MustChangePassword = true,
                SecurityStamp = Guid.NewGuid().ToString("N"),
                CreatedAt = DateTime.UtcNow
            }, ct);
            await context.SaveChangesAsync(ct);
            logger?.LogInformation("Provisioned bootstrap Coordinator account {Code}.", coordCode);
        }
    }

    private static async Task SeedDemoAccountsAndSampleRequestsAsync(
        CampusMaintenanceDbContext context,
        IPasswordHasher passwordHasher,
        ILogger? logger,
        CancellationToken ct)
    {
        if (await context.Users.AnyAsync(ct)) return;

        var teamElec = await context.MaintenanceTeams.FirstAsync(t => t.Code == "TEAM-ELEC", ct);
        var teamAv = await context.MaintenanceTeams.FirstAsync(t => t.Code == "TEAM-AV", ct);
        var teamNet = await context.MaintenanceTeams.FirstAsync(t => t.Code == "TEAM-NET", ct);
        var teamInfra = await context.MaintenanceTeams.FirstAsync(t => t.Code == "TEAM-INFRA", ct);

        var hash = passwordHasher.HashPassword(DemoPassword);
        var now = DateTime.UtcNow;

        var studentA = new User
        {
            AccountCode = "SV2026001",
            FullName = "Nguyễn Văn Minh",
            Email = "sv2026001@ms.ictu.edu.vn",
            Phone = "0912345601",
            PasswordHash = hash,
            Role = UserRole.Student,
            Status = UserStatus.Active,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedAt = now
        };
        var studentB = new User
        {
            AccountCode = "SV2026002",
            FullName = "Trần Thị Hoa",
            Email = "sv2026002@ms.ictu.edu.vn",
            Phone = "0912345602",
            PasswordHash = hash,
            Role = UserRole.Student,
            Status = UserStatus.Active,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedAt = now
        };
        var coordinator = new User
        {
            AccountCode = "COORD01",
            FullName = "Lê Thị Lan (Điều phối CSVC)",
            Email = "lan.facilities@ictu.edu.vn",
            Phone = "0988001100",
            PasswordHash = hash,
            Role = UserRole.Coordinator,
            Status = UserStatus.Active,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedAt = now
        };
        var coordinator2 = new User
        {
            AccountCode = "COORD02",
            FullName = "Đặng Anh Quân (Điều phối CSVC)",
            Email = "coord02@ictu.edu.vn",
            Phone = "0345588495",
            PasswordHash = hash,
            Role = UserRole.Coordinator,
            Status = UserStatus.Active,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedAt = now
        };
        var techElec = new User
        {
            AccountCode = "TECH-ELEC-01",
            FullName = "Phạm Văn Hùng (Kỹ thuật Điện)",
            Email = "hung.tech@ictu.edu.vn",
            Phone = "0988002201",
            PasswordHash = hash,
            Role = UserRole.Technician,
            Status = UserStatus.Active,
            MaintenanceTeamId = teamElec.Id,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedAt = now
        };
        var techAv = new User
        {
            AccountCode = "TECH-AV-01",
            FullName = "Vũ Minh Tuấn (Kỹ thuật AV)",
            Email = "tuan.tech@ictu.edu.vn",
            Phone = "0988002202",
            PasswordHash = hash,
            Role = UserRole.Technician,
            Status = UserStatus.Active,
            MaintenanceTeamId = teamAv.Id,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedAt = now
        };
        var techNet = new User
        {
            AccountCode = "TECH-NET-01",
            FullName = "Đỗ Quốc Bảo (Kỹ thuật Mạng)",
            Email = "bao.tech@ictu.edu.vn",
            Phone = "0988002203",
            PasswordHash = hash,
            Role = UserRole.Technician,
            Status = UserStatus.Active,
            MaintenanceTeamId = teamNet.Id,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedAt = now
        };
        var techInfra = new User
        {
            AccountCode = "TECH-INFRA-01",
            FullName = "Nguyễn Đức Mạnh (Kỹ thuật Hạ tầng)",
            Email = "manh.tech@ictu.edu.vn",
            Phone = "0988002204",
            PasswordHash = hash,
            Role = UserRole.Technician,
            Status = UserStatus.Active,
            MaintenanceTeamId = teamInfra.Id,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedAt = now
        };
        var admin = new User
        {
            AccountCode = "ADMIN01",
            FullName = "Quản trị Hệ thống ICTU",
            Email = "admin.campus@ictu.edu.vn",
            PasswordHash = hash,
            Role = UserRole.SuperAdmin,
            Status = UserStatus.Active,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedAt = now
        };

        await context.Users.AddRangeAsync([studentA, studentB, coordinator, coordinator2, techElec, techAv, techNet, techInfra, admin], ct);
        await context.SaveChangesAsync(ct);

        // Seed 3 realistic illustrative requests across ICTU lecture halls (C2, C3, C6)
        var roomC2201 = await context.Rooms.Include(r => r.Building).FirstAsync(r => r.QrToken == "QR-C2-201", ct);
        var roomC3501 = await context.Rooms.Include(r => r.Building).FirstAsync(r => r.QrToken == "QR-C3-501", ct);
        var roomC6401 = await context.Rooms.Include(r => r.Building).FirstAsync(r => r.QrToken == "QR-C6-401", ct);

        var catElec = await context.EquipmentCategories.FirstAsync(c => c.Code == "ELECTRICAL", ct);
        var catAv = await context.EquipmentCategories.FirstAsync(c => c.Code == "PROJECTOR_AV", ct);
        var catNet = await context.EquipmentCategories.FirstAsync(c => c.Code == "NETWORK", ct);

        // 1. Received request (waiting for Coordinator triage) — Room C2-201 broken fan
        var req1 = new MaintenanceRequest
        {
            TicketCode = "CMR-DEMO-C2-201-01",
            RoomId = roomC2201.Id,
            CategoryId = catElec.Id,
            ReporterId = studentA.Id,
            ReporterContact = studentA.Email!,
            Description = "Quạt trần dãy giữa phòng C2-201 không quay dù đã bật công tắc tường.",
            Status = RequestStatus.Received,
            CreatedAt = now.AddHours(-2),
            UpdatedAt = now.AddHours(-2),
            StatusLogs =
            [
                new RequestStatusLog
                {
                    ActorId = studentA.Id,
                    EventType = "CREATED",
                    ToStatus = RequestStatus.Received,
                    Note = "Sinh viên gửi báo hỏng.",
                    CreatedAt = now.AddHours(-2)
                }
            ]
        };

        // 2. Assigned request (waiting for AV technician pickup) — Lecture hall C3-501 projector
        var req2 = new MaintenanceRequest
        {
            TicketCode = "CMR-DEMO-C3-501-02",
            RoomId = roomC3501.Id,
            CategoryId = catAv.Id,
            ReporterId = studentA.Id,
            ReporterContact = studentA.Email!,
            Description = "Máy chiếu giảng đường C3-501 không nhận tín hiệu HDMI từ bục giảng.",
            AssignedTeamId = teamAv.Id,
            FinalPriority = PriorityLevel.Urgent,
            AccessNote = "Phòng trống từ 11:30 đến 13:15",
            Status = RequestStatus.Assigned,
            CreatedAt = now.AddHours(-5),
            UpdatedAt = now.AddHours(-4),
            StatusLogs =
            [
                new RequestStatusLog
                {
                    ActorId = studentA.Id,
                    EventType = "CREATED",
                    ToStatus = RequestStatus.Received,
                    Note = "Sinh viên gửi báo hỏng.",
                    CreatedAt = now.AddHours(-5)
                },
                new RequestStatusLog
                {
                    ActorId = coordinator.Id,
                    EventType = "ASSIGNED",
                    FromStatus = RequestStatus.Received,
                    ToStatus = RequestStatus.Assigned,
                    ToPriority = PriorityLevel.Urgent,
                    FieldName = "Team/Priority",
                    OldValue = "Unassigned",
                    NewValue = $"{teamAv.Name}|Urgent",
                    Note = "Ưu tiên cao vì có lịch giảng buổi chiều.",
                    CreatedAt = now.AddHours(-4)
                }
            ]
        };

        // 3. Resolved request (waiting for Coordinator verification & closure per CR-02!) — Lab C6-401 network
        var req3 = new MaintenanceRequest
        {
            TicketCode = "CMR-DEMO-C6-401-03",
            RoomId = roomC6401.Id,
            CategoryId = catNet.Id,
            ReporterId = studentB.Id,
            ReporterContact = studentB.Email!,
            Description = "Cổng mạng LAN dãy bàn số 3 phòng C6-401 bị lỏng đầu hạt, không có mạng.",
            AssignedTeamId = teamNet.Id,
            AssignedTechnicianId = techNet.Id,
            FinalPriority = PriorityLevel.Routine,
            ResolutionNote = "Đã bấm lại đầu hạt RJ45 cho 4 cổng dãy số 3 và đo thông mạng thành công.",
            ResolvedAt = now.AddHours(-1),
            Status = RequestStatus.Resolved,
            CreatedAt = now.AddDays(-1),
            UpdatedAt = now.AddHours(-1),
            StatusLogs =
            [
                new RequestStatusLog
                {
                    ActorId = studentB.Id,
                    EventType = "CREATED",
                    ToStatus = RequestStatus.Received,
                    Note = "Sinh viên gửi báo hỏng.",
                    CreatedAt = now.AddDays(-1)
                },
                new RequestStatusLog
                {
                    ActorId = coordinator.Id,
                    EventType = "ASSIGNED",
                    FromStatus = RequestStatus.Received,
                    ToStatus = RequestStatus.Assigned,
                    ToPriority = PriorityLevel.Routine,
                    FieldName = "Team/Priority",
                    OldValue = "Unassigned",
                    NewValue = $"{teamNet.Name}|Routine",
                    Note = "Giao Tổ Mạng kiểm tra đầu hạt.",
                    CreatedAt = now.AddHours(-20)
                },
                new RequestStatusLog
                {
                    ActorId = techNet.Id,
                    EventType = "WORK_STARTED",
                    FromStatus = RequestStatus.Assigned,
                    ToStatus = RequestStatus.InProgress,
                    FromPriority = PriorityLevel.Routine,
                    ToPriority = PriorityLevel.Routine,
                    Note = "Kỹ thuật viên đã xuống phòng C6-401 kiểm tra.",
                    CreatedAt = now.AddHours(-3)
                },
                new RequestStatusLog
                {
                    ActorId = techNet.Id,
                    EventType = "RESOLVED",
                    FromStatus = RequestStatus.InProgress,
                    ToStatus = RequestStatus.Resolved,
                    FromPriority = PriorityLevel.Routine,
                    ToPriority = PriorityLevel.Routine,
                    Note = "Đã bấm lại đầu hạt RJ45 cho 4 cổng dãy số 3 và đo thông mạng thành công.",
                    CreatedAt = now.AddHours(-1)
                }
            ]
        };

        await context.MaintenanceRequests.AddRangeAsync([req1, req2, req3], ct);
        await context.SaveChangesAsync(ct);

        logger?.LogInformation("Seeded Development demo accounts (password: {DemoPassword}) and 3 sample campus requests.", DemoPassword);
    }
}
