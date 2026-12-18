using CampusMaintenance.Domain.Services;
using FluentAssertions;
using Xunit;

namespace CampusMaintenance.UnitTests.Domain;

public sealed class WorkingDayCalculatorTests
{
    [Fact]
    public void CountWorkingDaysElapsed_SkipsSaturdayAndSunday()
    {
        // Friday 2026-12-18 03:00 UTC = 10:00 Vietnam time (UTC+7)
        var friday = new DateTime(2026, 12, 18, 3, 0, 0, DateTimeKind.Utc);
        var monday = new DateTime(2026, 12, 21, 3, 0, 0, DateTimeKind.Utc);
        var wednesday = new DateTime(2026, 12, 23, 3, 0, 0, DateTimeKind.Utc);

        WorkingDayCalculator.CountWorkingDaysElapsed(friday, monday).Should().Be(1);
        WorkingDayCalculator.HasExceededWorkingDays(friday, monday, 3).Should().BeFalse();

        WorkingDayCalculator.CountWorkingDaysElapsed(friday, wednesday).Should().Be(3);
        WorkingDayCalculator.HasExceededWorkingDays(friday, wednesday, 3).Should().BeTrue();
    }
}
