using FinTransfer.Domain.Enums;
using FinTransfer.Domain.Exceptions;

namespace FinTransfer.Domain.Entities;

public sealed class Transaction
{
    private readonly List<TransactionEntry> _entries = [];

    private Transaction()
    {
    }

    public Guid Id { get; private set; }

    public string ReferenceNumber { get; private set; } = null!;

    public TransactionType Type { get; private set; }

    public TransactionStatus Status { get; private set; }

    public decimal Amount { get; private set; }

    public Guid InitiatedByCustomerId { get; private set; }

    public string IdempotencyKey { get; private set; } = null!;

    public string RequestHash { get; private set; } = null!;

    public Guid SourceAccountId { get; private set; }

    public Guid DestinationAccountId { get; private set; }

    public string? FailureCode { get; private set; }

    public string? FailureMessage { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyCollection<TransactionEntry> Entries => _entries;

    public static Transaction Begin(
        TransactionType type,
        decimal amount,
        Guid initiatedByCustomerId,
        string idempotencyKey,
        string requestHash,
        Guid sourceAccountId,
        Guid destinationAccountId,
        string referenceNumber,
        DateTimeOffset createdAt)
    {
        if (!Enum.IsDefined(type))
        {
            throw new DomainException("transaction_type_invalid", "İşlem tipi geçersiz.");
        }

        if (initiatedByCustomerId == Guid.Empty)
        {
            throw new DomainException("customer_required", "İşlemi başlatan müşteri boş olamaz.");
        }

        if (sourceAccountId == Guid.Empty || destinationAccountId == Guid.Empty)
        {
            throw new DomainException("account_required", "Kaynak ve hedef hesap zorunludur.");
        }

        if (sourceAccountId == destinationAccountId)
        {
            throw new DomainException("accounts_must_differ", "Kaynak ve hedef hesap aynı olamaz.");
        }

        MoneyRules.EnsurePositive(amount);

        return new Transaction
        {
            Id = Guid.NewGuid(),
            ReferenceNumber = RequireToken(referenceNumber, FieldLengths.ReferenceNumber, "reference_number"),
            Type = type,
            Status = TransactionStatus.Pending,
            Amount = amount,
            InitiatedByCustomerId = initiatedByCustomerId,
            IdempotencyKey = RequireToken(idempotencyKey, FieldLengths.IdempotencyKey, "idempotency_key"),
            RequestHash = NormalizeHash(requestHash, "request_hash"),
            SourceAccountId = sourceAccountId,
            DestinationAccountId = destinationAccountId,
            CreatedAt = createdAt,
        };
    }

    public bool MatchesRequest(string requestHash)
    {
        return string.Equals(RequestHash, NormalizeHash(requestHash, "request_hash"), StringComparison.Ordinal);
    }

    public void Post(IReadOnlyList<LedgerLeg> legs)
    {
        ArgumentNullException.ThrowIfNull(legs);

        if (Status != TransactionStatus.Pending || _entries.Count > 0)
        {
            throw new DomainException("transaction_not_pending", "Yalnızca bekleyen işlem deftere yazılır.");
        }

        if (legs.Count != 2)
        {
            throw new DomainException("ledger_shape", "Bu işlem tam iki defter bacağı ister.");
        }

        var debit = FindSingle(legs, EntryDirection.Debit);
        var credit = FindSingle(legs, EntryDirection.Credit);
        EnsureShape(debit, credit);

        foreach (var leg in legs)
        {
            leg.Account.EnsureActive();
        }

        var projected = new Dictionary<Guid, decimal>();
        foreach (var leg in legs)
        {
            if (!projected.ContainsKey(leg.Account.Id))
            {
                projected[leg.Account.Id] = leg.Account.Balance;
            }

            projected[leg.Account.Id] = leg.Account.Project(leg.Direction, leg.Amount, projected[leg.Account.Id]);
        }

        var lineNumber = 1;
        foreach (var leg in legs)
        {
            leg.Account.Apply(leg.Direction, leg.Amount);
            _entries.Add(TransactionEntry.Create(
                Id,
                leg.Account.Id,
                leg.Direction,
                leg.Amount,
                lineNumber,
                CreatedAt));
            lineNumber++;
        }

        Status = TransactionStatus.Succeeded;
    }

    public void Fail(string code, string message)
    {
        if (Status != TransactionStatus.Pending || _entries.Count > 0)
        {
            throw new DomainException("transaction_not_pending", "Tamamlanmış veya satırı olan işlem başarısız yapılamaz.");
        }

        if (string.IsNullOrWhiteSpace(code) || code.Trim().Length > FieldLengths.FailureCode)
        {
            throw new DomainException("failure_code_invalid", "Hata kodu boş veya çok uzun.");
        }

        if (string.IsNullOrWhiteSpace(message) || message.Trim().Length > FieldLengths.FailureMessage)
        {
            throw new DomainException("failure_message_invalid", "Hata mesajı boş veya çok uzun.");
        }

        Status = TransactionStatus.Failed;
        FailureCode = code.Trim();
        FailureMessage = message.Trim();
    }

    private void EnsureShape(LedgerLeg debit, LedgerLeg credit)
    {
        if (debit.Amount != Amount || credit.Amount != Amount)
        {
            throw new DomainException(
                "ledger_unbalanced",
                "Borç ve alacak, işlem tutarına eşit olmalıdır.");
        }

        if (debit.Account.Id != SourceAccountId || credit.Account.Id != DestinationAccountId)
        {
            throw new DomainException("ledger_accounts", "Borç kaynak hesaba, alacak hedef hesaba yazılır.");
        }

        switch (Type)
        {
            case TransactionType.Deposit:
                EnsureTypes(debit, AccountType.SystemCash, credit, AccountType.CustomerLiability);
                EnsureOwner(credit.Account, "Yatırma, parayı alan müşterinin hesabına alacak yazar.");
                break;
            case TransactionType.Withdraw:
                EnsureTypes(debit, AccountType.CustomerLiability, credit, AccountType.SystemCash);
                EnsureOwner(debit.Account, "Çekme, parayı veren müşterinin hesabından borç yazar.");
                break;
            case TransactionType.Transfer:
                EnsureTypes(debit, AccountType.CustomerLiability, credit, AccountType.CustomerLiability);
                EnsureOwner(debit.Account, "Transfer, gönderen müşterinin hesabından borç yazar.");
                break;
            default:
                throw new DomainException("transaction_type_invalid", "İşlem tipi geçersiz.");
        }
    }

    private void EnsureOwner(Account account, string message)
    {
        if (account.CustomerId != InitiatedByCustomerId)
        {
            throw new DomainException("ledger_owner", message);
        }
    }

    private static void EnsureTypes(
        LedgerLeg debit,
        AccountType debitType,
        LedgerLeg credit,
        AccountType creditType)
    {
        if (debit.Account.Type != debitType || credit.Account.Type != creditType)
        {
            throw new DomainException("ledger_shape", "Defter bacakları bu işlem tipine uymuyor.");
        }
    }

    private static LedgerLeg FindSingle(IReadOnlyList<LedgerLeg> legs, EntryDirection direction)
    {
        var found = false;
        var match = default(LedgerLeg);
        foreach (var leg in legs)
        {
            if (leg.Direction != direction)
            {
                continue;
            }

            if (found)
            {
                throw new DomainException("ledger_shape", "İşlemde bir borç ve bir alacak olmalıdır.");
            }

            match = leg;
            found = true;
        }

        if (!found)
        {
            throw new DomainException("ledger_shape", "İşlemde bir borç ve bir alacak olmalıdır.");
        }

        return match;
    }

    private static string RequireToken(string value, int maxLength, string code)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException(code, "Alan boş olamaz.");
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength || trimmed.Any(char.IsWhiteSpace))
        {
            throw new DomainException(code, "Alan boşluk içeremez ve uzunluk sınırını aşamaz.");
        }

        return trimmed;
    }

    internal static string NormalizeHash(string hash, string code)
    {
        if (string.IsNullOrWhiteSpace(hash))
        {
            throw new DomainException(code, "Özet boş olamaz.");
        }

        var normalized = hash.Trim().ToLowerInvariant();
        if (normalized.Length != FieldLengths.Sha256Hex || normalized.Any(character => !Uri.IsHexDigit(character)))
        {
            throw new DomainException(code, "Özet 64 karakterlik onaltılık SHA-256 olmalıdır.");
        }

        return normalized;
    }
}
