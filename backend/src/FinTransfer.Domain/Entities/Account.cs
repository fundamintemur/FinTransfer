using System.Globalization;
using FinTransfer.Domain.Enums;
using FinTransfer.Domain.Exceptions;

namespace FinTransfer.Domain.Entities;

public sealed class Account
{
    private Account()
    {
    }

    public Guid Id { get; private set; }

    public Guid CustomerId { get; private set; }

    public string AccountNumber { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public decimal Balance { get; private set; }

    public AccountStatus Status { get; private set; }

    public AccountType Type { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Customer? Customer { get; private set; }

    public static Account Open(
        Guid customerId,
        string accountNumber,
        string name,
        AccountType type,
        DateTimeOffset createdAt)
    {
        if (customerId == Guid.Empty)
        {
            throw new DomainException("customer_required", "Hesabın bir müşterisi olmalıdır.");
        }

        if (!Enum.IsDefined(type))
        {
            throw new DomainException("account_type_invalid", "Hesap türü geçersiz.");
        }

        return new Account
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            AccountNumber = NormalizeAccountNumber(accountNumber),
            Name = RequireName(name),
            Balance = 0m,
            Status = AccountStatus.Active,
            Type = type,
            CreatedAt = createdAt,
        };
    }

    public void Rename(string name)
    {
        Name = RequireName(name);
    }

    public void Deactivate()
    {
        if (Type == AccountType.SystemCash)
        {
            throw new DomainException("system_account_protected", "Kasa hesabı pasife alınamaz.");
        }

        Status = AccountStatus.Passive;
    }

    public void Activate()
    {
        Status = AccountStatus.Active;
    }

    public void EnsureActive()
    {
        if (Status != AccountStatus.Active)
        {
            throw new AccountNotActiveException();
        }
    }

    internal decimal Project(EntryDirection direction, decimal amount, decimal currentBalance)
    {
        MoneyRules.EnsurePositive(amount);
        var next = currentBalance + Delta(direction, amount);
        if (next < 0)
        {
            throw new InsufficientBalanceException();
        }

        return next;
    }

    internal void Apply(EntryDirection direction, decimal amount)
    {
        EnsureActive();
        Balance = Project(direction, amount, Balance);
    }

    private decimal Delta(EntryDirection direction, decimal amount)
    {
        var debitIncreasesBalance = Type == AccountType.SystemCash;
        var increases = direction == EntryDirection.Debit
            ? debitIncreasesBalance
            : !debitIncreasesBalance;
        return increases ? amount : -amount;
    }

    private static string RequireName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("account_name_required", "Hesap adı boş olamaz.");
        }

        var trimmed = name.Trim();
        if (trimmed.Length > FieldLengths.AccountName)
        {
            throw new DomainException("account_name_too_long", "Hesap adı çok uzun.");
        }

        return trimmed;
    }

    public static string NormalizeAccountNumber(string accountNumber)
    {
        if (string.IsNullOrWhiteSpace(accountNumber))
        {
            throw new DomainException("account_number_required", "Hesap numarası boş olamaz.");
        }

        var normalized = accountNumber.Trim().ToUpper(CultureInfo.InvariantCulture);
        if (normalized.StartsWith("TR", StringComparison.Ordinal))
        {
            throw new DomainException(
                "account_number_not_iban",
                "Gerçek IBAN kullanılmaz. Hesap numarası FT- ile başlar.");
        }

        if (normalized.Length is < 13 or > FieldLengths.AccountNumber || !normalized.StartsWith("FT-", StringComparison.Ordinal))
        {
            throw new DomainException(
                "account_number_invalid",
                "Hesap numarası FT- ile başlar ve en fazla 32 karakterdir.");
        }

        for (var index = 3; index < normalized.Length; index++)
        {
            var character = normalized[index];
            var isDigit = character is >= '0' and <= '9';
            var isLetter = character is >= 'A' and <= 'Z';
            if (!isDigit && !isLetter)
            {
                throw new DomainException(
                    "account_number_invalid",
                    "Hesap numarasının gövdesi yalnızca harf ve rakam olabilir.");
            }
        }

        if (normalized.Length - 3 < 10)
        {
            throw new DomainException(
                "account_number_invalid",
                "Hesap numarasının gövdesi en az 10 karakter olmalıdır.");
        }

        return normalized;
    }
}
