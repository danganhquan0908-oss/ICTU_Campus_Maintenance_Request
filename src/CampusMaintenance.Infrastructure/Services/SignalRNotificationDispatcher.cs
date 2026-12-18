using CampusMaintenance.Application.DTOs.Requests;
using CampusMaintenance.Application.Interfaces;
using CampusMaintenance.Infrastructure.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace CampusMaintenance.Infrastructure.Services;

public sealed class SignalRNotificationDispatcher(
    IHubContext<MaintenanceHub> hubContext,
    ILogger<SignalRNotificationDispatcher> logger) : INotificationDispatcher
{
    public async Task DispatchRequestCreatedAsync(MaintenanceRequestDto request, CancellationToken cancellationToken = default)
    {
        try
        {
            await hubContext.Clients.Group(MaintenanceHub.CoordinatorsGroup)
                .SendAsync("RequestCreated", request, cancellationToken);

            if (!string.IsNullOrWhiteSpace(request.ReporterAccountCode))
            {
                await hubContext.Clients.Group(MaintenanceHub.GetStudentGroup(request.ReporterAccountCode))
                    .SendAsync("RequestCreated", request, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "SignalR dispatch failed for RequestCreated {TicketCode}.", request.TicketCode);
        }
    }

    public async Task DispatchRequestUpdatedAsync(
        MaintenanceRequestDto request,
        string eventType,
        string? note = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var payload = new
            {
                Request = request,
                EventType = eventType,
                Note = note,
                Timestamp = DateTime.UtcNow
            };

            await hubContext.Clients.Group(MaintenanceHub.CoordinatorsGroup)
                .SendAsync("RequestUpdated", payload, cancellationToken);

            // R05: Notify ONLY the owning Student, never other students
            if (!string.IsNullOrWhiteSpace(request.ReporterAccountCode))
            {
                await hubContext.Clients.Group(MaintenanceHub.GetStudentGroup(request.ReporterAccountCode))
                    .SendAsync("RequestUpdated", payload, cancellationToken);
            }

            if (request.AssignedTeamId.HasValue)
            {
                await hubContext.Clients.Group(MaintenanceHub.GetTeamGroup(request.AssignedTeamId.Value))
                    .SendAsync("RequestUpdated", payload, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "SignalR dispatch failed for RequestUpdated {TicketCode}.", request.TicketCode);
        }
    }

    public async Task DispatchStaleResolvedAlertAsync(int staleCount, IReadOnlyList<string> ticketCodes, CancellationToken cancellationToken = default)
    {
        try
        {
            await hubContext.Clients.Group(MaintenanceHub.CoordinatorsGroup)
                .SendAsync("StaleResolvedAlert", new { StaleCount = staleCount, TicketCodes = ticketCodes, Timestamp = DateTime.UtcNow }, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "SignalR dispatch failed for StaleResolvedAlert.");
        }
    }
}
