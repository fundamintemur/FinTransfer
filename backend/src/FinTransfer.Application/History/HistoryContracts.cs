namespace FinTransfer.Application.History;

public sealed class HistoryQuery
{
    public DateTimeOffset? From { get; set; }

    public DateTimeOffset? To { get; set; }

    public string? Type { get; set; }

    public string? Status { get; set; }

    public string? MinAmount { get; set; }

    public string? MaxAmount { get; set; }

    public int? Page { get; set; }

    public int? PageSize { get; set; }

    public string? Sort { get; set; }

    public string? Direction { get; set; }
}

public sealed record TransactionListItemResponse(
    Guid Id,
    string ReferenceNumber,
    string Type,
    string Status,
    string Amount,
    Guid SourceAccountId,
    Guid DestinationAccountId,
    string? FailureCode,
    DateTimeOffset CreatedAt);

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
