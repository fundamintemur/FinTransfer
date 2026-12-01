namespace FinTransfer.Application.Accounts;

public sealed record CreateAccountRequest(string Name, Guid? CustomerId);

public sealed record ChangeAccountStatusRequest(string Status);

public sealed record AccountResponse(
    Guid Id,
    Guid CustomerId,
    string AccountNumber,
    string Name,
    string Balance,
    string Currency,
    string Status,
    string Type,
    DateTimeOffset CreatedAt);

public sealed record BalanceResponse(Guid AccountId, string Balance, string Currency);
