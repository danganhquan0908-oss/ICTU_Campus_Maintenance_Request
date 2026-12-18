using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CampusMaintenance.Application.DTOs.Common;
using CampusMaintenance.Domain.Enums;
using CampusMaintenance.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CampusMaintenance.Api.Middlewares;

public sealed class SecurityStampValidationMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IServiceScopeFactory scopeFactory)
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            await next(context);
            return;
        }

        var idClaim = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var stampClaim = context.User.FindFirstValue("security_stamp");
        if (!int.TryParse(idClaim, out var userId) || string.IsNullOrWhiteSpace(stampClaim))
        {
            await RejectAsync(context, StatusCodes.Status401Unauthorized, "Phiên đăng nhập không hợp lệ.");
            return;
        }

        using var scope = scopeFactory.CreateScope();
        var account = await scope.ServiceProvider.GetRequiredService<CampusMaintenanceDbContext>()
            .Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.Status, u.SecurityStamp })
            .FirstOrDefaultAsync(context.RequestAborted);

        if (account is null
            || account.Status != UserStatus.Active
            || string.IsNullOrWhiteSpace(account.SecurityStamp)
            || !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(stampClaim),
                Encoding.UTF8.GetBytes(account.SecurityStamp)))
        {
            await RejectAsync(context, StatusCodes.Status401Unauthorized, "Phiên đăng nhập đã hết hạn hoặc bị thu hồi.");
            return;
        }

        var mustChangePassword = string.Equals(context.User.FindFirstValue("must_change_password"), "true", StringComparison.OrdinalIgnoreCase);
        var path = context.Request.Path;
        var allowed = path.StartsWithSegments("/api/auth/change-password")
            || path.StartsWithSegments("/api/auth/me")
            || path.StartsWithSegments("/api/auth/logout");
        if (mustChangePassword && !allowed)
        {
            await RejectAsync(context, StatusCodes.Status403Forbidden, "Vui lòng đổi mật khẩu trước khi sử dụng hệ thống.");
            return;
        }

        await next(context);
    }

    private static async Task RejectAsync(HttpContext context, int statusCode, string message)
    {
        context.Response.StatusCode = statusCode;
        await context.Response.WriteAsJsonAsync(ApiResponse.Fail(message), context.RequestAborted);
    }
}
