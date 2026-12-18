using System.ComponentModel.DataAnnotations;
using CampusMaintenance.Domain.Enums;

namespace CampusMaintenance.Application.DTOs.Auth;

public sealed class LoginRequest
{
    [Required(ErrorMessage = "Vui lòng nhập MSSV hoặc mã nhân sự.")]
    [MaxLength(64)]
    public string AccountCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu.")]
    [MaxLength(128)]
    public string Password { get; set; } = string.Empty;
}

public sealed class RegisterStudentRequest
{
    [Required(ErrorMessage = "Vui lòng nhập MSSV.")]
    [StringLength(32, MinimumLength = 4, ErrorMessage = "MSSV phải từ 4 đến 32 ký tự.")]
    public string AccountCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập họ và tên.")]
    [StringLength(120, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập email ICTU hoặc email liên hệ.")]
    [EmailAddress(ErrorMessage = "Địa chỉ email không hợp lệ.")]
    [MaxLength(160)]
    public string Email { get; set; } = string.Empty;

    [MaxLength(24)]
    public string? Phone { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu.")]
    [StringLength(128, MinimumLength = 12, ErrorMessage = "Mật khẩu phải dài ít nhất 12 ký tự.")]
    public string Password { get; set; } = string.Empty;
}

public sealed class CreateStaffAccountRequest
{
    [Required]
    [StringLength(32, MinimumLength = 3)]
    public string AccountCode { get; set; } = string.Empty;

    [Required]
    [StringLength(120, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [EmailAddress]
    [MaxLength(160)]
    public string? Email { get; set; }

    [MaxLength(24)]
    public string? Phone { get; set; }

    [Required]
    public UserRole Role { get; set; }

    public int? MaintenanceTeamId { get; set; }

    [Required]
    [StringLength(128, MinimumLength = 12)]
    public string Password { get; set; } = string.Empty;
}

public sealed class ChangePasswordRequest
{
    [Required]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required]
    [MinLength(12)]
    public string NewPassword { get; set; } = string.Empty;
}

public sealed class ResetPasswordRequest
{
    [Required]
    public string AccountCode { get; set; } = string.Empty;

    [Required]
    [MinLength(12)]
    public string NewPassword { get; set; } = string.Empty;
}

public sealed class LoginResponse
{
    public string Token { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public int UserId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public bool MustChangePassword { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public int? MaintenanceTeamId { get; set; }
    public string? MaintenanceTeamCode { get; set; }
    public string? MaintenanceTeamName { get; set; }
}

public sealed class CurrentUserDto
{
    public int Id { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public UserStatus Status { get; set; }
    public bool MustChangePassword { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public int? MaintenanceTeamId { get; set; }
    public string? MaintenanceTeamCode { get; set; }
    public string? MaintenanceTeamName { get; set; }
}

public sealed class UserSummaryDto
{
    public int Id { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public UserStatus Status { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public int? MaintenanceTeamId { get; set; }
    public string? MaintenanceTeamName { get; set; }
}

public sealed record MicrosoftSsoConfigResponse(bool Enabled, string? StudentEmailDomain);

public sealed class MicrosoftExchangeRequest
{
    [Required]
    public string Code { get; set; } = string.Empty;
}
