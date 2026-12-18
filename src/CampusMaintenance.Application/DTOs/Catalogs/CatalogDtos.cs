using System.ComponentModel.DataAnnotations;
using CampusMaintenance.Domain.Enums;

namespace CampusMaintenance.Application.DTOs.Catalogs;

public sealed class BuildingDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public int RoomCount { get; set; }
}

public sealed class RoomDto
{
    public int Id { get; set; }
    public int BuildingId { get; set; }
    public string BuildingCode { get; set; } = string.Empty;
    public string BuildingName { get; set; } = string.Empty;
    public string RoomNumber { get; set; } = string.Empty;
    public int Floor { get; set; }
    public RoomType RoomType { get; set; }
    public string QrToken { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

public sealed class CreateBuildingRequest
{
    [Required, StringLength(20, MinimumLength = 1)]
    public string Code { get; set; } = string.Empty;

    [Required, StringLength(120, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(300)]
    public string? Description { get; set; }
}

public sealed class CreateRoomRequest
{
    [Required]
    public int BuildingId { get; set; }

    [Required, StringLength(30, MinimumLength = 1)]
    public string RoomNumber { get; set; } = string.Empty;

    [Range(0, 50)]
    public int Floor { get; set; } = 1;

    public RoomType RoomType { get; set; } = RoomType.Classroom;

    [MaxLength(64)]
    public string? QrToken { get; set; }
}

public sealed class EquipmentCategoryDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

public sealed class CreateCategoryRequest
{
    [Required, StringLength(32, MinimumLength = 2)]
    public string Code { get; set; } = string.Empty;

    [Required, StringLength(120, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(120, MinimumLength = 2)]
    public string NameEn { get; set; } = string.Empty;
}

public sealed class MaintenanceTeamDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public List<TeamTechnicianDto> Technicians { get; set; } = [];
}

public sealed class TeamTechnicianDto
{
    public int Id { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Phone { get; set; }
}

public sealed class CreateTeamRequest
{
    [Required, StringLength(32, MinimumLength = 2)]
    public string Code { get; set; } = string.Empty;

    [Required, StringLength(120, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(120, MinimumLength = 2)]
    public string NameEn { get; set; } = string.Empty;

    [MaxLength(300)]
    public string? Description { get; set; }
}
