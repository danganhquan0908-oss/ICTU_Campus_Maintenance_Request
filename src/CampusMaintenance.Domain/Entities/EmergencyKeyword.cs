namespace CampusMaintenance.Domain.Entities;

public class EmergencyKeyword
{
    public int Id { get; set; }
    public string Keyword { get; set; } = string.Empty;
    public bool IsNegativeMatch { get; set; }
    public bool IsActive { get; set; } = true;
}
