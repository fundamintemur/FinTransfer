namespace FinTransfer.Application.Customers;

public sealed record CreateCustomerRequest(string FirstName, string LastName, string Email, string Password);

public sealed record UpdateCustomerRequest(string FirstName, string LastName, bool? IsActive);

public sealed record CustomerResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    string Role,
    bool IsActive,
    DateTimeOffset CreatedAt);
