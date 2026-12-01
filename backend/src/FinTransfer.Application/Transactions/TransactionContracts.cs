namespace FinTransfer.Application.Transactions;

public sealed record DepositRequest(Guid AccountId, string Amount);

public sealed record WithdrawRequest(Guid AccountId, string Amount);

public sealed record TransferRequest(
    Guid SourceAccountId,
    Guid? DestinationAccountId,
    string? DestinationAccountNumber,
    string Amount);

public sealed record TransactionEntryResponse(
    Guid Id,
    Guid AccountId,
    string Direction,
    string Amount,
    int LineNumber);

public sealed record TransactionResponse(
    Guid Id,
    string ReferenceNumber,
    string Type,
    string Status,
    string Amount,
    Guid SourceAccountId,
    Guid DestinationAccountId,
    string? FailureCode,
    DateTimeOffset CreatedAt,
    IReadOnlyList<TransactionEntryResponse> Entries);
