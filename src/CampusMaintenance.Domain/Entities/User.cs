using CampusMaintenance.Domain.Enums;

namespace CampusMaintenance.Domain.Entities;

public class User
{
    public int Id { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Student;
    public UserStatus Status { get; set; } = UserStatus.Active;
    public bool MustChangePassword { get; set; }
    public string SecurityStamp { get; set; } = Guid.NewGuid().ToString("N");
    public string? Email { get; set; }
    public string? Phone { get; set; }

    public int? MaintenanceTeamId { get; set; }
    public MaintenanceTeam? MaintenanceTeam { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<MaintenanceRequest> ReportedRequests { get; set; } = new List<MaintenanceRequest>();
    public ICollection<MaintenanceRequest> AssignedTechnicianRequests { get; set; } = new List<MaintenanceRequest>();
    public ICollection<MaintenanceRequest> ClosedCoordinatorRequests { get; set; } = new List<MaintenanceRequest>();
    public ICollection<RequestStatusLog> HandledStatusLogs { get; set; } = new List<RequestStatusLog>();
}
