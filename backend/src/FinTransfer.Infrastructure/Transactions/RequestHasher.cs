using System.Security.Cryptography;
using System.Text;
using FinTransfer.Domain;
using FinTransfer.Domain.Enums;

namespace FinTransfer.Infrastructure.Transactions;

public static class RequestHasher
{
    public static string Compute(TransactionType type, decimal amount, Guid sourceAccountId, Guid destinationAccountId)
    {
        var canonical = string.Join(
            '|',
            type,
            Money.Format(amount),
            sourceAccountId.ToString("D"),
            destinationAccountId.ToString("D"));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
    }
}
