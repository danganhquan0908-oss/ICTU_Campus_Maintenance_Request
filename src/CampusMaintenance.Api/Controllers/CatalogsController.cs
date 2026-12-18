using CampusMaintenance.Application.DTOs.Auth;
using CampusMaintenance.Application.DTOs.Catalogs;
using CampusMaintenance.Application.DTOs.Common;
using CampusMaintenance.Application.Interfaces;
using CampusMaintenance.Domain.Entities;
using CampusMaintenance.Domain.Enums;
using CampusMaintenance.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusMaintenance.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class CatalogsController(
    CampusMaintenanceDbContext context,
    IPasswordHasher passwordHasher) : ControllerBase
{
    [HttpGet("buildings")]
    [Authorize]
    public async Task<IActionResult> GetBuildings(CancellationToken cancellationToken)
    {
        var buildings = await context.Buildings
            .Where(b => b.IsActive)
            .OrderBy(b => b.Code)
            .Select(b => new BuildingDto
            {
                Id = b.Id,
                Code = b.Code,
                Name = b.Name,
                Description = b.Description,
                IsActive = b.IsActive,
                RoomCount = b.Rooms.Count(r => r.IsActive)
            })
            .ToListAsync(cancellationToken);

        return Ok(ApiResponse<List<BuildingDto>>.Ok(buildings));
    }

    /// <summary>
    /// Allows anonymous lookup by qrToken (for classroom QR scan landing before sign-in)
    /// as well as authenticated building/room browsing.
    /// </summary>
    [HttpGet("rooms")]
    [AllowAnonymous]
    public async Task<IActionResult> GetRooms(
        [FromQuery] int? buildingId,
        [FromQuery] string? buildingCode,
        [FromQuery] string? qrToken,
        CancellationToken cancellationToken)
    {
        var query = context.Rooms
            .Include(r => r.Building)
            .Where(r => r.IsActive && r.Building != null && r.Building.IsActive)
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(qrToken))
        {
            var token = qrToken.Trim().ToLowerInvariant();
            query = query.Where(r => r.QrToken.ToLower() == token);
        }
        else if (User.Identity?.IsAuthenticated != true)
        {
            return Unauthorized(ApiResponse.Fail("Vui lòng đăng nhập để xem danh sách phòng học."));
        }

        if (buildingId.HasValue)
            query = query.Where(r => r.BuildingId == buildingId.Value);

        if (!string.IsNullOrWhiteSpace(buildingCode))
        {
            var code = buildingCode.Trim().ToLowerInvariant();
            query = query.Where(r => r.Building != null && r.Building.Code.ToLower() == code);
        }

        var rooms = await query
            .OrderBy(r => r.Building!.Code)
            .ThenBy(r => r.Floor)
            .ThenBy(r => r.RoomNumber)
            .Select(r => new RoomDto
            {
                Id = r.Id,
                BuildingId = r.BuildingId,
                BuildingCode = r.Building!.Code,
                BuildingName = r.Building.Name,
                RoomNumber = r.RoomNumber,
                Floor = r.Floor,
                RoomType = r.RoomType,
                QrToken = r.QrToken,
                IsActive = r.IsActive
            })
            .ToListAsync(cancellationToken);

        return Ok(ApiResponse<List<RoomDto>>.Ok(rooms));
    }

    [HttpGet("categories")]
    [Authorize]
    public async Task<IActionResult> GetCategories(CancellationToken cancellationToken)
    {
        var categories = await context.EquipmentCategories
            .Where(c => c.IsActive)
            .OrderBy(c => c.Id)
            .Select(c => new EquipmentCategoryDto
            {
                Id = c.Id,
                Code = c.Code,
                Name = c.Name,
                NameEn = c.NameEn,
                IsActive = c.IsActive
            })
            .ToListAsync(cancellationToken);

        return Ok(ApiResponse<List<EquipmentCategoryDto>>.Ok(categories));
    }

    [HttpGet("teams")]
    [Authorize]
    public async Task<IActionResult> GetTeams(CancellationToken cancellationToken)
    {
        var teams = await context.MaintenanceTeams
            .Where(t => t.IsActive)
            .Include(t => t.Members.Where(m => m.Role == UserRole.Technician && m.Status == UserStatus.Active))
            .OrderBy(t => t.Code)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var dtos = teams.Select(t => new MaintenanceTeamDto
        {
            Id = t.Id,
            Code = t.Code,
            Name = t.Name,
            NameEn = t.NameEn,
            Description = t.Description,
            IsActive = t.IsActive,
            Technicians = t.Members
                .OrderBy(m => m.FullName)
                .Select(m => new TeamTechnicianDto
                {
                    Id = m.Id,
                    AccountCode = m.AccountCode,
                    FullName = m.FullName,
                    Phone = m.Phone
                })
                .ToList()
        }).ToList();

        return Ok(ApiResponse<List<MaintenanceTeamDto>>.Ok(dtos));
    }

    [HttpPost("buildings")]
    [Authorize(Roles = "SuperAdmin")]
    public async Task<IActionResult> CreateBuilding([FromBody] CreateBuildingRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest(ApiResponse.Fail("Thông tin tòa nhà không hợp lệ."));

        var code = request.Code.Trim().ToUpperInvariant();
        if (await context.Buildings.AnyAsync(b => b.Code.ToLower() == code.ToLower(), cancellationToken))
            return Conflict(ApiResponse.Fail($"Mã tòa nhà '{code}' đã tồn tại."));

        var building = new Building
        {
            Code = code,
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            IsActive = true
        };

        await context.Buildings.AddAsync(building, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        return StatusCode(StatusCodes.Status201Created, ApiResponse<BuildingDto>.Ok(new BuildingDto
        {
            Id = building.Id,
            Code = building.Code,
            Name = building.Name,
            Description = building.Description,
            IsActive = building.IsActive,
            RoomCount = 0
        }, "Tạo tòa nhà thành công."));
    }

    [HttpPost("rooms")]
    [Authorize(Roles = "SuperAdmin")]
    public async Task<IActionResult> CreateRoom([FromBody] CreateRoomRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest(ApiResponse.Fail("Thông tin phòng học không hợp lệ."));

        var building = await context.Buildings.FirstOrDefaultAsync(b => b.Id == request.BuildingId && b.IsActive, cancellationToken);
        if (building is null) return NotFound(ApiResponse.Fail("Không tìm thấy tòa nhà."));

        var roomNumber = request.RoomNumber.Trim().ToUpperInvariant();
        if (await context.Rooms.AnyAsync(r => r.BuildingId == building.Id && r.RoomNumber.ToLower() == roomNumber.ToLower(), cancellationToken))
            return Conflict(ApiResponse.Fail($"Phòng '{roomNumber}' đã tồn tại trong tòa {building.Code}."));

        var qrToken = string.IsNullOrWhiteSpace(request.QrToken)
            ? $"QR-{building.Code}-{roomNumber}"
            : request.QrToken.Trim().ToUpperInvariant();

        if (await context.Rooms.AnyAsync(r => r.QrToken.ToLower() == qrToken.ToLower(), cancellationToken))
            return Conflict(ApiResponse.Fail($"Mã QR '{qrToken}' đã được sử dụng."));

        var room = new Room
        {
            BuildingId = building.Id,
            RoomNumber = roomNumber,
            Floor = request.Floor,
            RoomType = request.RoomType,
            QrToken = qrToken,
            IsActive = true
        };

        await context.Rooms.AddAsync(room, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        return StatusCode(StatusCodes.Status201Created, ApiResponse<RoomDto>.Ok(new RoomDto
        {
            Id = room.Id,
            BuildingId = building.Id,
            BuildingCode = building.Code,
            BuildingName = building.Name,
            RoomNumber = room.RoomNumber,
            Floor = room.Floor,
            RoomType = room.RoomType,
            QrToken = room.QrToken,
            IsActive = room.IsActive
        }, "Tạo phòng học thành công."));
    }

    [HttpPost("categories")]
    [Authorize(Roles = "SuperAdmin")]
    public async Task<IActionResult> CreateCategory([FromBody] CreateCategoryRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest(ApiResponse.Fail("Thông tin hạng mục thiết bị không hợp lệ."));

        var code = request.Code.Trim().ToUpperInvariant();
        if (await context.EquipmentCategories.AnyAsync(c => c.Code.ToLower() == code.ToLower(), cancellationToken))
            return Conflict(ApiResponse.Fail($"Mã hạng mục '{code}' đã tồn tại."));

        var category = new EquipmentCategory
        {
            Code = code,
            Name = request.Name.Trim(),
            NameEn = request.NameEn.Trim(),
            IsActive = true
        };

        await context.EquipmentCategories.AddAsync(category, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        return StatusCode(StatusCodes.Status201Created, ApiResponse<EquipmentCategoryDto>.Ok(new EquipmentCategoryDto
        {
            Id = category.Id,
            Code = category.Code,
            Name = category.Name,
            NameEn = category.NameEn,
            IsActive = category.IsActive
        }, "Tạo hạng mục thành công."));
    }

    [HttpPost("teams")]
    [Authorize(Roles = "SuperAdmin")]
    public async Task<IActionResult> CreateTeam([FromBody] CreateTeamRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest(ApiResponse.Fail("Thông tin Tổ/Đội bảo trì không hợp lệ."));

        var code = request.Code.Trim().ToUpperInvariant();
        if (await context.MaintenanceTeams.AnyAsync(t => t.Code.ToLower() == code.ToLower(), cancellationToken))
            return Conflict(ApiResponse.Fail($"Mã Tổ/Đội '{code}' đã tồn tại."));

        var team = new MaintenanceTeam
        {
            Code = code,
            Name = request.Name.Trim(),
            NameEn = request.NameEn.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            IsActive = true
        };

        await context.MaintenanceTeams.AddAsync(team, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        return StatusCode(StatusCodes.Status201Created, ApiResponse<MaintenanceTeamDto>.Ok(new MaintenanceTeamDto
        {
            Id = team.Id,
            Code = team.Code,
            Name = team.Name,
            NameEn = team.NameEn,
            Description = team.Description,
            IsActive = team.IsActive
        }, "Tạo Tổ/Đội bảo trì thành công."));
    }

    [HttpGet("users")]
    [Authorize(Roles = "SuperAdmin")]
    public async Task<IActionResult> GetUsers(CancellationToken cancellationToken)
    {
        var users = await context.Users
            .Include(u => u.MaintenanceTeam)
            .OrderBy(u => u.Role)
            .ThenBy(u => u.AccountCode)
            .Select(u => new UserSummaryDto
            {
                Id = u.Id,
                AccountCode = u.AccountCode,
                FullName = u.FullName,
                Role = u.Role,
                Status = u.Status,
                Email = u.Email,
                Phone = u.Phone,
                MaintenanceTeamId = u.MaintenanceTeamId,
                MaintenanceTeamName = u.MaintenanceTeam != null ? u.MaintenanceTeam.Name : null
            })
            .ToListAsync(cancellationToken);

        return Ok(ApiResponse<List<UserSummaryDto>>.Ok(users));
    }

    [HttpPost("users")]
    [Authorize(Roles = "SuperAdmin")]
    public async Task<IActionResult> CreateStaffAccount([FromBody] CreateStaffAccountRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest(ApiResponse.Fail("Dữ liệu tài khoản không hợp lệ."));

        if (request.Password.Length < 12
            || !request.Password.Any(char.IsUpper)
            || !request.Password.Any(char.IsLower)
            || !request.Password.Any(char.IsDigit)
            || !request.Password.Any(ch => !char.IsLetterOrDigit(ch)))
        {
            return BadRequest(ApiResponse.Fail("Mật khẩu phải ≥12 ký tự gồm chữ hoa, chữ thường, số và ký tự đặc biệt."));
        }

        if (request.Role == UserRole.Technician)
        {
            if (!request.MaintenanceTeamId.HasValue)
                return BadRequest(ApiResponse.Fail("Kỹ thuật viên bắt buộc phải thuộc một Tổ/Đội bảo trì."));

            var teamExists = await context.MaintenanceTeams.AnyAsync(t => t.Id == request.MaintenanceTeamId.Value && t.IsActive, cancellationToken);
            if (!teamExists)
                return BadRequest(ApiResponse.Fail("Tổ/Đội bảo trì không tồn tại."));
        }

        var code = request.AccountCode.Trim().ToUpperInvariant();
        if (await context.Users.AnyAsync(u => u.AccountCode.ToLower() == code.ToLower(), cancellationToken))
            return Conflict(ApiResponse.Fail($"Mã tài khoản '{code}' đã tồn tại."));

        var user = new User
        {
            AccountCode = code,
            FullName = request.FullName.Trim(),
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim().ToLowerInvariant(),
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            PasswordHash = passwordHasher.HashPassword(request.Password),
            Role = request.Role,
            Status = UserStatus.Active,
            MaintenanceTeamId = request.Role == UserRole.Technician ? request.MaintenanceTeamId : null,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedAt = DateTime.UtcNow
        };

        await context.Users.AddAsync(user, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        return StatusCode(StatusCodes.Status201Created, ApiResponse<UserSummaryDto>.Ok(new UserSummaryDto
        {
            Id = user.Id,
            AccountCode = user.AccountCode,
            FullName = user.FullName,
            Role = user.Role,
            Status = user.Status,
            Email = user.Email,
            Phone = user.Phone,
            MaintenanceTeamId = user.MaintenanceTeamId
        }, "Tạo tài khoản thành công."));
    }
}
