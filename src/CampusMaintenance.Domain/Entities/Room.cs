using CampusMaintenance.Domain.Enums;

namespace CampusMaintenance.Domain.Entities;

public class Room
{
    public int Id { get; set; }
    public int BuildingId { get; set; }
    public Building? Building { get; set; }

    public string RoomNumber { get; set; } = string.Empty;
    public int Floor { get; set; } = 1;
    public RoomType RoomType { get; set; } = RoomType.Classroom;
    public string QrToken { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public ICollection<MaintenanceRequest> Requests { get; set; } = new List<MaintenanceRequest>();
}
