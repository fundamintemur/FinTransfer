using FinTransfer.Application.Accounts;
using FinTransfer.Application.Customers;

namespace FinTransfer.Application.Abstractions;

public interface ICustomerService
{
    Task<CustomerResponse> CreateAsync(CreateCustomerRequest request, CancellationToken cancellationToken);

    Task<CustomerResponse> UpdateAsync(Guid customerId, UpdateCustomerRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<CustomerResponse>> ListAsync(CancellationToken cancellationToken);

    Task<CustomerResponse> GetAsync(Guid customerId, CancellationToken cancellationToken);

    Task<IReadOnlyList<AccountResponse>> ListAccountsAsync(Guid customerId, CancellationToken cancellationToken);
}

public interface IAccountService
{
    Task<AccountResponse> CreateAsync(CreateAccountRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<AccountResponse>> ListAsync(CancellationToken cancellationToken);

    Task<AccountResponse> GetAsync(Guid accountId, CancellationToken cancellationToken);

    Task<BalanceResponse> GetBalanceAsync(Guid accountId, CancellationToken cancellationToken);

    Task<AccountResponse> ChangeStatusAsync(Guid accountId, ChangeAccountStatusRequest request, CancellationToken cancellationToken);
}
