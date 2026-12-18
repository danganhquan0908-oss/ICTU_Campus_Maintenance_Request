using CampusMaintenance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMaintenance.Infrastructure.Configurations;

public sealed class BuildingConfiguration : IEntityTypeConfiguration<Building>
{
    public void Configure(EntityTypeBuilder<Building> builder)
    {
        builder.ToTable("buildings");
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Code).IsRequired().HasMaxLength(20);
        builder.Property(b => b.Name).IsRequired().HasMaxLength(120);
        builder.Property(b => b.Description).HasMaxLength(300);
        builder.HasIndex(b => b.Code).IsUnique();
    }
}

public sealed class RoomConfiguration : IEntityTypeConfiguration<Room>
{
    public void Configure(EntityTypeBuilder<Room> builder)
    {
        builder.ToTable("rooms");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.RoomNumber).IsRequired().HasMaxLength(30);
        builder.Property(r => r.QrToken).IsRequired().HasMaxLength(64);
        builder.HasIndex(r => new { r.BuildingId, r.RoomNumber }).IsUnique();
        builder.HasIndex(r => r.QrToken).IsUnique();

        builder.HasOne(r => r.Building)
            .WithMany(b => b.Rooms)
            .HasForeignKey(r => r.BuildingId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class EquipmentCategoryConfiguration : IEntityTypeConfiguration<EquipmentCategory>
{
    public void Configure(EntityTypeBuilder<EquipmentCategory> builder)
    {
        builder.ToTable("equipment_categories");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Code).IsRequired().HasMaxLength(32);
        builder.Property(c => c.Name).IsRequired().HasMaxLength(120);
        builder.Property(c => c.NameEn).IsRequired().HasMaxLength(120);
        builder.HasIndex(c => c.Code).IsUnique();
    }
}

public sealed class MaintenanceTeamConfiguration : IEntityTypeConfiguration<MaintenanceTeam>
{
    public void Configure(EntityTypeBuilder<MaintenanceTeam> builder)
    {
        builder.ToTable("maintenance_teams");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Code).IsRequired().HasMaxLength(32);
        builder.Property(t => t.Name).IsRequired().HasMaxLength(120);
        builder.Property(t => t.NameEn).IsRequired().HasMaxLength(120);
        builder.Property(t => t.Description).HasMaxLength(300);
        builder.HasIndex(t => t.Code).IsUnique();
    }
}

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.HasKey(u => u.Id);
        builder.Property(u => u.AccountCode).IsRequired().HasMaxLength(64);
        builder.Property(u => u.FullName).IsRequired().HasMaxLength(120);
        builder.Property(u => u.PasswordHash).IsRequired().HasMaxLength(512);
        builder.Property(u => u.SecurityStamp).IsRequired().HasMaxLength(64);
        builder.Property(u => u.Email).HasMaxLength(160);
        builder.Property(u => u.Phone).HasMaxLength(24);
        builder.HasIndex(u => u.AccountCode).IsUnique();
        builder.HasIndex(u => u.Email);

        builder.HasOne(u => u.MaintenanceTeam)
            .WithMany(t => t.Members)
            .HasForeignKey(u => u.MaintenanceTeamId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class EmergencyKeywordConfiguration : IEntityTypeConfiguration<EmergencyKeyword>
{
    public void Configure(EntityTypeBuilder<EmergencyKeyword> builder)
    {
        builder.ToTable("emergency_keywords");
        builder.HasKey(k => k.Id);
        builder.Property(k => k.Keyword).IsRequired().HasMaxLength(120);
        builder.HasIndex(k => new { k.Keyword, k.IsNegativeMatch }).IsUnique();
    }
}

public sealed class MaintenanceRequestConfiguration : IEntityTypeConfiguration<MaintenanceRequest>
{
    public void Configure(EntityTypeBuilder<MaintenanceRequest> builder)
    {
        builder.ToTable("maintenance_requests");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.TicketCode).IsRequired().HasMaxLength(64);
        builder.Property(r => r.ReporterContact).IsRequired().HasMaxLength(160);
        builder.Property(r => r.Description).IsRequired().HasMaxLength(2500);
        builder.Property(r => r.AccessNote).HasMaxLength(300);
        builder.Property(r => r.ResolutionNote).HasMaxLength(1000);
        builder.Property(r => r.ClosureReason).HasMaxLength(500);
        builder.Property(r => r.RowVersion).IsRequired().IsConcurrencyToken();

        builder.HasIndex(r => r.TicketCode).IsUnique();
        builder.HasIndex(r => new { r.Status, r.FinalPriority, r.CreatedAt });
        builder.HasIndex(r => new { r.RoomId, r.CategoryId, r.Status });
        builder.HasIndex(r => r.ReporterId);
        builder.HasIndex(r => r.AssignedTeamId);

        builder.HasOne(r => r.Room)
            .WithMany(room => room.Requests)
            .HasForeignKey(r => r.RoomId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.Category)
            .WithMany(c => c.Requests)
            .HasForeignKey(r => r.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.Reporter)
            .WithMany(u => u.ReportedRequests)
            .HasForeignKey(r => r.ReporterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.AssignedTeam)
            .WithMany(t => t.AssignedRequests)
            .HasForeignKey(r => r.AssignedTeamId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.AssignedTechnician)
            .WithMany(u => u.AssignedTechnicianRequests)
            .HasForeignKey(r => r.AssignedTechnicianId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.ClosedByCoordinator)
            .WithMany(u => u.ClosedCoordinatorRequests)
            .HasForeignKey(r => r.ClosedByCoordinatorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.DuplicateOfRequest)
            .WithMany()
            .HasForeignKey(r => r.DuplicateOfRequestId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RequestAttachmentConfiguration : IEntityTypeConfiguration<RequestAttachment>
{
    public void Configure(EntityTypeBuilder<RequestAttachment> builder)
    {
        builder.ToTable("request_attachments");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.StorageKey).IsRequired().HasMaxLength(256);
        builder.Property(a => a.FileUrl).IsRequired().HasMaxLength(256);
        builder.Property(a => a.MediaType).IsRequired().HasMaxLength(64);

        builder.HasOne(a => a.Request)
            .WithMany(r => r.Attachments)
            .HasForeignKey(a => a.RequestId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(a => a.UploadedBy)
            .WithMany()
            .HasForeignKey(a => a.UploadedById)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RequestStatusLogConfiguration : IEntityTypeConfiguration<RequestStatusLog>
{
    public void Configure(EntityTypeBuilder<RequestStatusLog> builder)
    {
        builder.ToTable("request_status_logs");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.EventType).IsRequired().HasMaxLength(64);
        builder.Property(l => l.FieldName).HasMaxLength(64);
        builder.Property(l => l.OldValue).HasMaxLength(500);
        builder.Property(l => l.NewValue).HasMaxLength(500);
        builder.Property(l => l.Note).HasMaxLength(1000);
        builder.HasIndex(l => new { l.RequestId, l.CreatedAt });

        builder.HasOne(l => l.Request)
            .WithMany(r => r.StatusLogs)
            .HasForeignKey(l => l.RequestId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(l => l.Actor)
            .WithMany(u => u.HandledStatusLogs)
            .HasForeignKey(l => l.ActorId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
