namespace FinTransfer.API.Helpers;

public enum PeriodKind { Daily, Weekly, Monthly }

/// <summary>[StartUtc, EndUtc) aralığı: başlangıç dahil, bitiş hariç.</summary>
public record ReportPeriod(DateOnly StartDate, DateOnly EndDate, DateTime StartUtc, DateTime EndUtc)
{
    public static ReportPeriod For(PeriodKind kind, DateOnly date, TimeZoneInfo zone)
    {
        var start = kind switch
        {
            PeriodKind.Weekly => date.AddDays(-(((int)date.DayOfWeek + 6) % 7)), // Pazartesi
            PeriodKind.Monthly => new DateOnly(date.Year, date.Month, 1),
            _ => date
        };
        var endExclusive = kind switch
        {
            PeriodKind.Weekly => start.AddDays(7),
            PeriodKind.Monthly => start.AddMonths(1),
            _ => start.AddDays(1)
        };
        return new ReportPeriod(start, endExclusive.AddDays(-1), ToUtc(start, zone), ToUtc(endExclusive, zone));
    }

    private static DateTime ToUtc(DateOnly day, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), zone);
}
