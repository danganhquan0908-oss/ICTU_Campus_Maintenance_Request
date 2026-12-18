using CampusMaintenance.Domain.Enums;

namespace CampusMaintenance.Domain.Entities;

public class RequestAttachment
{
    public int Id { get; set; }
    public int RequestId { get; set; }
    public MaintenanceRequest? Request { get; set; }

    public int UploadedById { get; set; }
    public User? UploadedBy { get; set; }

    public AttachmentStage Stage { get; set; } = AttachmentStage.Reported;
    public string StorageKey { get; set; } = string.Empty;
    public string FileUrl { get; set; } = string.Empty;
    public string MediaType { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
