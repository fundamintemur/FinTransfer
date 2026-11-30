namespace FinTransfer.Domain.Enums;

/// <summary>
/// Ödev kağıdındaki Completed, bu modelde Succeeded'dır.
/// </summary>
public enum TransactionStatus
{
    Pending = 1,
    Succeeded = 2,
    Failed = 3,
}
