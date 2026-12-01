using FinTransfer.Application.Transactions;

namespace FinTransfer.Application.Abstractions;

public interface ITransactionService
{
    Task<TransactionResponse> DepositAsync(DepositRequest request, string idempotencyKey, CancellationToken cancellationToken);

    Task<TransactionResponse> WithdrawAsync(WithdrawRequest request, string idempotencyKey, CancellationToken cancellationToken);

    Task<TransactionResponse> TransferAsync(TransferRequest request, string idempotencyKey, CancellationToken cancellationToken);

    Task<TransactionResponse> GetAsync(Guid transactionId, CancellationToken cancellationToken);
}
