namespace FinTransfer.API.Models;

public enum UserRole { Customer, Admin }
public enum TransactionType { Deposit, Withdraw, Transfer }
public enum TransactionStatus { Completed, Failed }
public enum EntryDirection { Debit, Credit }

public class Customer
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Email { get; set; } = "";
    public string? Phone { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<Account> Accounts { get; set; } = new();
}

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; }
    public Guid? CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Account
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string AccountNumber { get; set; } = "";
    public Guid CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public string Currency { get; set; } = "TRY";
    public decimal Balance { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Finansal kayıt. Yalnızca eklenir; güncelleme ve silme veritabanı trigger'ı ile engellenir.</summary>
public class Transaction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ReferenceNumber { get; set; } = "";
    public TransactionType Type { get; set; }
    public TransactionStatus Status { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "";
    public Guid? SourceAccountId { get; set; }
    public Account? SourceAccount { get; set; }
    public Guid? DestinationAccountId { get; set; }
    public Account? DestinationAccount { get; set; }
    public string? Description { get; set; }
    public string? FailureReason { get; set; }
    public Guid InitiatedByUserId { get; set; }
    public string? IdempotencyKey { get; set; }
    public string? RequestHash { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<TransactionEntry> Entries { get; set; } = new();
}

public class TransactionEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TransactionId { get; set; }
    public Transaction? Transaction { get; set; }
    public Guid AccountId { get; set; }
    public Account? Account { get; set; }
    public EntryDirection Direction { get; set; }
    public decimal Amount { get; set; }
    public decimal BalanceAfter { get; set; }
}
