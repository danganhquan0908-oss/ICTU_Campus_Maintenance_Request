namespace CampusMaintenance.Domain.Entities;

public class EquipmentCategory
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public ICollection<MaintenanceRequest> Requests { get; set; } = new List<MaintenanceRequest>();
}
