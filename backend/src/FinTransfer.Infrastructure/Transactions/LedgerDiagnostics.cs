using System.Collections.Concurrent;

namespace FinTransfer.Infrastructure.Transactions;

/// <summary>
/// Test dikişi. Üretimde kural kümesi boştur. Entegrasyon testi, yalnızca kendi
/// Idempotency-Key değerini işaretler. Commit'ten hemen önce o anahtar patlar ve
/// transaction geri alınır. Başka bir testin işlemi bu kümeden etkilenmez.
/// </summary>
public static class LedgerDiagnostics
{
    private static readonly ConcurrentDictionary<string, byte> ArmedKeys = new(StringComparer.Ordinal);

    public static void Arm(string idempotencyKey) => ArmedKeys[idempotencyKey] = 0;

    public static void Disarm(string idempotencyKey) => ArmedKeys.TryRemove(idempotencyKey, out _);

    public static void ThrowIfArmed(string idempotencyKey)
    {
        if (ArmedKeys.ContainsKey(idempotencyKey))
        {
            throw new InvalidOperationException("Transfer commit edilmeden kesildi.");
        }
    }
}
