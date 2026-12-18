namespace CampusMaintenance.Domain.Services;

/// <summary>
/// Working-day (Monday-Friday, Vietnam UTC+7) helper for internal SLA tracking (e.g. stale Resolved alerts).
/// </summary>
public static class WorkingDayCalculator
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    public static int CountWorkingDaysElapsed(DateTime startUtc, DateTime endUtc)
    {
        if (endUtc <= startUtc) return 0;

        var startDate = DateOnly.FromDateTime(NormalizeUtc(startUtc) + VietnamOffset);
        var endDate = DateOnly.FromDateTime(NormalizeUtc(endUtc) + VietnamOffset);
        if (endDate <= startDate) return 0;

        var workingDays = 0;
        var cursor = startDate.AddDays(1);
        while (cursor <= endDate)
        {
            if (cursor.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            {
                workingDays++;
            }
            cursor = cursor.AddDays(1);
        }

        return workingDays;
    }

    public static bool HasExceededWorkingDays(DateTime startUtc, DateTime nowUtc, int workingDaysThreshold)
    {
        if (workingDaysThreshold <= 0) return true;
        return CountWorkingDaysElapsed(startUtc, nowUtc) >= workingDaysThreshold;
    }

    private static DateTime NormalizeUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
