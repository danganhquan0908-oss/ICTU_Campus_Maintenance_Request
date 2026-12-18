using System.Security.Claims;
using System.Security.Cryptography;
using CampusMaintenance.Api.Services;
using CampusMaintenance.Application.DTOs.Auth;
using CampusMaintenance.Application.DTOs.Common;
using CampusMaintenance.Application.Interfaces;
using CampusMaintenance.Domain.Entities;
using CampusMaintenance.Domain.Enums;
using CampusMaintenance.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.IdentityModel.Tokens;

namespace CampusMaintenance.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AuthController(
    CampusMaintenanceDbContext context,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    LoginAttemptTracker loginAttemptTracker,
    IMicrosoftSsoService microsoftSso,
    IMemoryCache memoryCache,
    IWebHostEnvironment environment,
    IConfiguration configuration,
    ILogger<AuthController> logger) : ControllerBase
{
    private static readonly TimeSpan MicrosoftStateTtl = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan MicrosoftExchangeCodeTtl = TimeSpan.FromSeconds(30);

    private sealed record PendingMicrosoftAuthState(string Nonce, string CodeVerifier, string RedirectUri);

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest(ApiResponse.Fail("Dữ liệu đăng nhập không hợp lệ."));

        var normalizedCode = request.AccountCode.Trim();
        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var attemptKey = $"{clientIp}:{normalizedCode.ToUpperInvariant()}";

        if (loginAttemptTracker.TryGetRemainingLockout(attemptKey, out var remaining))
        {
            Response.Headers["Retry-After"] = Math.Max(1, (int)Math.Ceiling(remaining.TotalSeconds)).ToString();
            return StatusCode(StatusCodes.Status429TooManyRequests,
                ApiResponse.Fail("Bạn đã đăng nhập sai quá nhiều lần. Vui lòng thử lại sau."));
        }

        var user = await context.Users
            .Include(u => u.MaintenanceTeam)
            .FirstOrDefaultAsync(u =>
                u.AccountCode.ToLower() == normalizedCode.ToLower() ||
                (u.Email != null && u.Email.ToLower() == normalizedCode.ToLower()),
                cancellationToken);

        var valid = user is not null
            && user.Status == UserStatus.Active
            && passwordHasher.VerifyPassword(request.Password, user.PasswordHash);

        if (!valid || user is null)
        {
            loginAttemptTracker.RecordFailure(attemptKey);
            return Unauthorized(ApiResponse.Fail("MSSV/mã tài khoản hoặc mật khẩu không chính xác."));
        }

        loginAttemptTracker.RecordSuccess(attemptKey);
        var (token, expiresAt) = tokenService.GenerateToken(user);
        return Ok(ApiResponse<LoginResponse>.Ok(MapLoginResponse(user, token, expiresAt), "Đăng nhập thành công."));
    }

    /// <summary>
    /// Student self-registration strictly locked to UserRole.Student on the server.
    /// Staff accounts (Coordinator/Technician) can only be created by SuperAdmin.
    /// </summary>
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> RegisterStudent([FromBody] RegisterStudentRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return BadRequest(ApiResponse.Fail("Thông tin đăng ký chưa hợp lệ. Vui lòng kiểm tra lại các trường bắt buộc."));

        if (!IsStrongPassword(request.Password))
            return BadRequest(ApiResponse.Fail("Mật khẩu phải có ít nhất 12 ký tự, gồm chữ hoa, chữ thường, số và ký tự đặc biệt."));

        var normalizedCode = request.AccountCode.Trim().ToUpperInvariant();
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();

        var exists = await context.Users.AnyAsync(
            u => u.AccountCode.ToLower() == normalizedCode.ToLower()
              || (u.Email != null && u.Email.ToLower() == normalizedEmail),
            cancellationToken);

        if (exists)
            return Conflict(ApiResponse.Fail("MSSV hoặc email này đã tồn tại trên hệ thống."));

        var student = new User
        {
            AccountCode = normalizedCode,
            FullName = request.FullName.Trim(),
            Email = normalizedEmail,
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            PasswordHash = passwordHasher.HashPassword(request.Password),
            Role = UserRole.Student, // Strictly enforced server-side
            Status = UserStatus.Active,
            MustChangePassword = false,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedAt = DateTime.UtcNow
        };

        await context.Users.AddAsync(student, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        var (token, expiresAt) = tokenService.GenerateToken(student);
        logger.LogInformation("Student account {AccountCode} registered.", normalizedCode);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<LoginResponse>.Ok(MapLoginResponse(student, token, expiresAt), "Đăng ký tài khoản sinh viên thành công."));
    }

    [HttpGet("demo-hints")]
    [AllowAnonymous]
    public IActionResult GetDemoHints()
    {
        if (!environment.IsDevelopment() || !configuration.GetValue<bool>("Seed:EnableDemoData"))
            return NotFound();

        return Ok(ApiResponse<object>.Ok(new
        {
            Password = DbInitializer.DemoPassword,
            Accounts = new[]
            {
                new { AccountCode = "SV2026001", Role = "Student", LabelVi = "Sinh viên A (Nguyễn Văn Minh)", LabelEn = "Student A (Nguyen Van Minh)" },
                new { AccountCode = "SV2026002", Role = "Student", LabelVi = "Sinh viên B (Trần Thị Hoa)", LabelEn = "Student B (Tran Thi Hoa)" },
                new { AccountCode = "COORD01", Role = "Coordinator", LabelVi = "Điều phối viên CSVC (Lê Thị Lan)", LabelEn = "Facilities Coordinator (Le Thi Lan)" },
                new { AccountCode = "TECH-ELEC-01", Role = "Technician", LabelVi = "Kỹ thuật viên Điện (Phạm Văn Hùng)", LabelEn = "Electrical Technician (Pham Van Hung)" },
                new { AccountCode = "TECH-AV-01", Role = "Technician", LabelVi = "Kỹ thuật viên AV (Vũ Minh Tuấn)", LabelEn = "AV Technician (Vu Minh Tuan)" },
                new { AccountCode = "ADMIN01", Role = "SuperAdmin", LabelVi = "Quản trị Hệ thống (SuperAdmin)", LabelEn = "System Administrator" }
            }
        }));
    }

    [HttpGet("microsoft/config")]
    [AllowAnonymous]
    public IActionResult GetMicrosoftSsoConfig() =>
        Ok(ApiResponse<MicrosoftSsoConfigResponse>.Ok(new MicrosoftSsoConfigResponse(microsoftSso.IsConfigured, microsoftSso.StudentEmailDomain)));

    [HttpGet("microsoft/login")]
    [AllowAnonymous]
    public IActionResult StartMicrosoftLogin()
    {
        if (!microsoftSso.IsConfigured)
            return Redirect("/#sso_error=not_configured");

        var redirectUri = $"{Request.Scheme}://{Request.Host.ToUriComponent()}{Request.PathBase}{microsoftSso.CallbackPath}";
        var authRequest = microsoftSso.CreateAuthorizationRequest(redirectUri);
        memoryCache.Set($"ms-sso-state:{authRequest.State}",
            new PendingMicrosoftAuthState(authRequest.Nonce, authRequest.CodeVerifier, redirectUri),
            MicrosoftStateTtl);
        return Redirect(authRequest.AuthorizationUrl);
    }

    /// <summary>
    /// Microsoft Entra ID SSO callback: opens access to ANY active ICTU student (auto-provisions Student on first login,
    /// with NO dormitory RoomAssignment restriction).
    /// </summary>
    [HttpGet("microsoft/callback")]
    [AllowAnonymous]
    public async Task<IActionResult> MicrosoftCallback(
        [FromQuery] string? code,
        [FromQuery] string? state,
        [FromQuery] string? error,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(error) || string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(state))
            return Redirect("/#sso_error=cancelled");

        var stateKey = $"ms-sso-state:{state.Trim()}";
        if (!memoryCache.TryGetValue(stateKey, out PendingMicrosoftAuthState? pending) || pending is null)
            return Redirect("/#sso_error=invalid_state");
        memoryCache.Remove(stateKey);

        MicrosoftIdentity identity;
        try
        {
            identity = await microsoftSso.ExchangeCodeAndValidateAsync(code.Trim(), pending.RedirectUri, pending.CodeVerifier, pending.Nonce, cancellationToken);
        }
        catch (MicrosoftSsoException ex)
        {
            return Redirect($"#sso_error={Uri.EscapeDataString(ex.ErrorCode)}");
        }
        catch
        {
            return Redirect("/#sso_error=provider_error");
        }

        var normalizedEmail = identity.Email.Trim().ToLowerInvariant();
        var inferredCode = (identity.InferredAccountCode ?? normalizedEmail.Split('@')[0]).ToUpperInvariant();

        var user = await context.Users
            .Include(u => u.MaintenanceTeam)
            .FirstOrDefaultAsync(u =>
                (u.Email != null && u.Email.ToLower() == normalizedEmail)
                || u.AccountCode.ToLower() == inferredCode.ToLower(),
                cancellationToken);

        if (user is null)
        {
            // Auto-provision active Student account on first verified ICTU Microsoft SSO sign-in
            user = new User
            {
                AccountCode = inferredCode,
                FullName = string.IsNullOrWhiteSpace(identity.DisplayName) ? inferredCode : identity.DisplayName,
                Email = normalizedEmail,
                PasswordHash = passwordHasher.HashPassword(Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)) + "!Aa1"),
                Role = UserRole.Student,
                Status = UserStatus.Active,
                MustChangePassword = false,
                SecurityStamp = Guid.NewGuid().ToString("N"),
                CreatedAt = DateTime.UtcNow
            };
            await context.Users.AddAsync(user, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Auto-provisioned Student {AccountCode} via Microsoft SSO.", user.AccountCode);
        }

        if (user.Status != UserStatus.Active)
            return Redirect("/#sso_error=inactive_account");

        var (token, expiresAt) = tokenService.GenerateToken(user, bypassPasswordChange: true);
        var loginResponse = MapLoginResponse(user, token, expiresAt, isSso: true);
        var exchangeCode = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        memoryCache.Set($"ms-sso-code:{exchangeCode}", loginResponse, MicrosoftExchangeCodeTtl);
        return Redirect($"/#sso_code={Uri.EscapeDataString(exchangeCode)}");
    }

    [HttpPost("microsoft/exchange")]
    [AllowAnonymous]
    public IActionResult ExchangeMicrosoftCode([FromBody] MicrosoftExchangeRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ApiResponse.Fail("Mã xác thực không hợp lệ."));
        var key = $"ms-sso-code:{request.Code.Trim()}";
        if (!memoryCache.TryGetValue(key, out LoginResponse? response) || response is null)
            return Unauthorized(ApiResponse.Fail("Phiên đăng nhập Microsoft đã hết hạn hoặc đã được sử dụng."));
        memoryCache.Remove(key);
        return Ok(ApiResponse<LoginResponse>.Ok(response, "Đăng nhập Microsoft thành công."));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> GetCurrentUser(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized(ApiResponse.Fail("Phiên làm việc không hợp lệ."));
        var user = await context.Users
            .Include(u => u.MaintenanceTeam)
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId && u.Status == UserStatus.Active, cancellationToken);

        if (user is null) return Unauthorized(ApiResponse.Fail("Tài khoản không hoạt động."));
        var isSso = string.Equals(User.FindFirstValue("auth_method"), "microsoft", StringComparison.OrdinalIgnoreCase);

        return Ok(ApiResponse<CurrentUserDto>.Ok(new CurrentUserDto
        {
            Id = user.Id,
            AccountCode = user.AccountCode,
            FullName = user.FullName,
            Role = user.Role,
            Status = user.Status,
            MustChangePassword = !isSso && user.MustChangePassword,
            Email = user.Email,
            Phone = user.Phone,
            MaintenanceTeamId = user.MaintenanceTeamId,
            MaintenanceTeamCode = user.MaintenanceTeam?.Code,
            MaintenanceTeamName = user.MaintenanceTeam?.Name
        }));
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest(ApiResponse.Fail("Mật khẩu mới phải dài ít nhất 12 ký tự."));
        if (!TryGetUserId(out var userId)) return Unauthorized();

        var user = await context.Users.Include(u => u.MaintenanceTeam).FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null || user.Status != UserStatus.Active) return Unauthorized();

        if (!passwordHasher.VerifyPassword(request.CurrentPassword, user.PasswordHash))
            return BadRequest(ApiResponse.Fail("Mật khẩu hiện tại không chính xác."));
        if (!IsStrongPassword(request.NewPassword) || request.NewPassword == request.CurrentPassword)
            return BadRequest(ApiResponse.Fail("Mật khẩu mới cần ≥12 ký tự (chữ hoa, chữ thường, số, ký tự đặc biệt) và khác mật khẩu cũ."));

        user.PasswordHash = passwordHasher.HashPassword(request.NewPassword);
        user.MustChangePassword = false;
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        await context.SaveChangesAsync(cancellationToken);

        var (token, expiresAt) = tokenService.GenerateToken(user);
        return Ok(ApiResponse<LoginResponse>.Ok(MapLoginResponse(user, token, expiresAt), "Đổi mật khẩu thành công."));
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();
        var user = await context.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null) return Unauthorized();

        user.SecurityStamp = Guid.NewGuid().ToString("N");
        await context.SaveChangesAsync(cancellationToken);
        return Ok(ApiResponse.Ok("Đã đăng xuất và thu hồi phiên đăng nhập."));
    }

    [HttpPost("reset-password")]
    [Authorize(Roles = "Coordinator,SuperAdmin")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || !IsStrongPassword(request.NewPassword))
            return BadRequest(ApiResponse.Fail("Mật khẩu mới phải ≥12 ký tự gồm chữ hoa, chữ thường, số và ký tự đặc biệt."));

        var code = request.AccountCode.Trim().ToLowerInvariant();
        var user = await context.Users.FirstOrDefaultAsync(u => u.AccountCode.ToLower() == code, cancellationToken);
        if (user is null) return NotFound(ApiResponse.Fail("Không tìm thấy tài khoản."));

        user.PasswordHash = passwordHasher.HashPassword(request.NewPassword);
        user.MustChangePassword = true;
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        await context.SaveChangesAsync(cancellationToken);

        return Ok(ApiResponse.Ok("Đã đặt lại mật khẩu thành công."));
    }

    private bool TryGetUserId(out int userId) => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);

    private static LoginResponse MapLoginResponse(User user, string token, DateTime expiresAt, bool isSso = false) => new()
    {
        Token = token,
        ExpiresAt = expiresAt,
        UserId = user.Id,
        AccountCode = user.AccountCode,
        FullName = user.FullName,
        Role = user.Role,
        MustChangePassword = !isSso && user.MustChangePassword,
        Email = user.Email,
        Phone = user.Phone,
        MaintenanceTeamId = user.MaintenanceTeamId,
        MaintenanceTeamCode = user.MaintenanceTeam?.Code,
        MaintenanceTeamName = user.MaintenanceTeam?.Name
    };

    private static bool IsStrongPassword(string password) => password.Length >= 12
        && password.Any(char.IsUpper)
        && password.Any(char.IsLower)
        && password.Any(char.IsDigit)
        && password.Any(ch => !char.IsLetterOrDigit(ch));
}
