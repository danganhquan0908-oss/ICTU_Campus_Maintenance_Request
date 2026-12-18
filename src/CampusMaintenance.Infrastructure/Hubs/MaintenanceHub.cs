using System.Security.Claims;
using CampusMaintenance.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace CampusMaintenance.Infrastructure.Hubs;

/// <summary>
/// Clean SignalR hub for real-time maintenance updates across Students (own tickets only per R05),
/// Coordinators, and Maintenance Teams. All KTX/SOS/Parking/Billing events are removed.
/// </summary>
[Authorize]
public sealed class MaintenanceHub : Hub
{
    public const string CoordinatorsGroup = "Group_Coordinators";
    public static string GetUserGroup(int userId) => $"user_{userId}";
    public static string GetStudentGroup(string accountCode) => $"student_{accountCode.Trim().ToUpperInvariant()}";
    public static string GetTeamGroup(int teamId) => $"team_{teamId}";

    public override async Task OnConnectedAsync()
    {
        var user = Context.User;
        if (user?.Identity?.IsAuthenticated == true)
        {
            var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var role = user.FindFirst(ClaimTypes.Role)?.Value;
            var accountCode = user.FindFirst("account_code")?.Value;
            var teamIdRaw = user.FindFirst("team_id")?.Value;

            if (int.TryParse(userId, out var parsedId))
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, GetUserGroup(parsedId));
            }

            if (string.Equals(role, UserRole.Student.ToString(), StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(accountCode))
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, GetStudentGroup(accountCode));
            }
            else if (string.Equals(role, UserRole.Technician.ToString(), StringComparison.OrdinalIgnoreCase)
                && int.TryParse(teamIdRaw, out var teamId) && teamId > 0)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, GetTeamGroup(teamId));
            }
            else if (string.Equals(role, UserRole.Coordinator.ToString(), StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, UserRole.SuperAdmin.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, CoordinatorsGroup);
            }
        }

        await base.OnConnectedAsync();
    }
}
