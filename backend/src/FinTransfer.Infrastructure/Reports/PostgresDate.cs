namespace FinTransfer.Infrastructure.Reports;

/// <summary>
/// PostgreSQL date_trunc. Yalnızca LINQ içinde çevrilir.
/// </summary>
public static class PostgresDate
{
    public static DateTimeOffset Truncate(string field, DateTimeOffset timestamp)
        => throw new InvalidOperationException("date_trunc yalnızca sorguda kullanılır.");
}
