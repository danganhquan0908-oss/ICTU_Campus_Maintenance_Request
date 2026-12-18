using CampusMaintenance.Application.Interfaces;
using CampusMaintenance.Application.Services;

namespace CampusMaintenance.Api.BackgroundServices;

/// <summary>
/// Replaces DormFix's 48-hour student auto-close worker (CR-02).
/// Periodically alerts Coordinators when Resolved requests remain unverified beyond the working-day threshold.
/// Never auto-closes tickets silently; Coordinator verification remains authoritative.
/// </summary>
public sealed class StaleResolvedReminderWorker(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<StaleResolvedReminderWorker> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var thresholdDays = configuration.GetValue("EmergencyGuardrail:StaleResolvedWorkingDays", MaintenanceRequestService.DefaultStaleResolvedWorkingDays);
        using var timer = new PeriodicTimer(PollInterval);
        do
        {
            try
            {
                await CheckStaleResolvedAsync(thresholdDays, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "StaleResolvedReminderWorker cycle failed.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task CheckStaleResolvedAsync(int thresholdDays, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<MaintenanceRequestService>();
        var notifications = scope.ServiceProvider.GetRequiredService<INotificationDispatcher>();

        var stale = await service.FlagStaleResolvedRequestsAsync(DateTime.UtcNow, thresholdDays, cancellationToken);
        if (stale.Count == 0) return;

        var ticketCodes = stale.Select(r => r.TicketCode).ToList();
        await notifications.DispatchStaleResolvedAlertAsync(stale.Count, ticketCodes, cancellationToken);
        logger.LogInformation("Flagged {Count} stale Resolved requests awaiting Coordinator verification (> {Days} working days).", stale.Count, thresholdDays);
    }
}
