using FinTransfer.API.Helpers;
using FinTransfer.API.Models;

namespace FinTransfer.API.DTOs;

public record AuthResponse(string Token, DateTime ExpiresAt, string Email, string Role, Guid? CustomerId);

public record CustomerResponse(Guid Id, string FirstName, string LastName, string Email, string? Phone, DateTime CreatedAt);

public record AccountResponse(Guid Id, string AccountNumber, Guid CustomerId, string CustomerName, string Currency,
    decimal Balance, bool IsActive, DateTime CreatedAt);

public record BalanceResponse(Guid AccountId, string AccountNumber, string Currency, decimal Balance, DateTime AsOf);

public record EntryResponse(Guid AccountId, string AccountNumber, EntryDirection Direction, decimal Amount, decimal BalanceAfter);

public record TransactionResponse(Guid Id, string ReferenceNumber, TransactionType Type, TransactionStatus Status,
    decimal Amount, string Currency, string? SourceAccountNumber, string? DestinationAccountNumber,
    string? Description, string? FailureReason, DateTime CreatedAt, IReadOnlyList<EntryResponse> Entries);

public record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public record PeriodReportResponse(DateOnly StartDate, DateOnly EndDate, string TimeZone, ReportSummary Summary);

public record AccountReportResponse(Guid AccountId, string AccountNumber, string Currency, DateOnly StartDate,
    DateOnly EndDate, string TimeZone, ReportSummary Summary);
