using System.ComponentModel.DataAnnotations;
using FinTransfer.API.Models;

namespace FinTransfer.API.DTOs;

public class RegisterRequest
{
    [Required, StringLength(100)] public string FirstName { get; set; } = "";
    [Required, StringLength(100)] public string LastName { get; set; } = "";
    [Required, EmailAddress, StringLength(254)] public string Email { get; set; } = "";
    [StringLength(30)] public string? Phone { get; set; }

    [Required, StringLength(128, MinimumLength = 8)]
    [RegularExpression(@"^(?=.*\p{L})(?=.*\d).+$", ErrorMessage = "Şifre en az bir harf ve bir rakam içermelidir.")]
    public string Password { get; set; } = "";
}

public class LoginRequest
{
    [Required, EmailAddress, StringLength(254)] public string Email { get; set; } = "";
    [Required, StringLength(128)] public string Password { get; set; } = "";
}

public class CustomerRequest
{
    [Required, StringLength(100)] public string FirstName { get; set; } = "";
    [Required, StringLength(100)] public string LastName { get; set; } = "";
    [Required, EmailAddress, StringLength(254)] public string Email { get; set; } = "";
    [StringLength(30)] public string? Phone { get; set; }
}

public class CreateAccountRequest
{
    /// <summary>Yalnızca Admin için zorunlu. Müşteri her zaman kendi adına hesap açar.</summary>
    public Guid? CustomerId { get; set; }
    [Required, StringLength(3, MinimumLength = 3)] public string Currency { get; set; } = "TRY";
}

public class AccountStatusRequest
{
    [Required] public bool? IsActive { get; set; }
}

public class MoneyRequest
{
    [Required] public Guid? AccountId { get; set; }
    [Required] public decimal? Amount { get; set; }
    [StringLength(250)] public string? Description { get; set; }
}

public class TransferRequest
{
    [Required] public Guid? SourceAccountId { get; set; }
    [Required, RegularExpression(@"^\d{16}$", ErrorMessage = "Hesap numarası 16 haneli olmalıdır.")]
    public string DestinationAccountNumber { get; set; } = "";
    [Required] public decimal? Amount { get; set; }
    [StringLength(250)] public string? Description { get; set; }
}

public class TransactionQuery
{
    public TransactionType? Type { get; set; }
    public TransactionStatus? Status { get; set; }
    public Guid? AccountId { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
    public decimal? MinAmount { get; set; }
    public decimal? MaxAmount { get; set; }
    [RegularExpression("^(date|amount)$")] public string SortBy { get; set; } = "date";
    [RegularExpression("^(asc|desc)$")] public string SortDirection { get; set; } = "desc";
    [Range(1, 100000)] public int Page { get; set; } = 1;
    [Range(1, 100)] public int PageSize { get; set; } = 20;
}
