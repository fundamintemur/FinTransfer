using FinTransfer.Domain.Enums;
using FinTransfer.Domain.Exceptions;

namespace FinTransfer.Domain.Entities;

public sealed class Customer
{
    public const string SystemEmail = "system@fintransfer.local";
    public const string SystemPasswordPlaceholder = "login-disabled";

    private readonly List<Account> _accounts = [];

    private Customer()
    {
    }

    public Guid Id { get; private set; }

    public string FirstName { get; private set; } = null!;

    public string LastName { get; private set; } = null!;

    public string Email { get; private set; } = null!;

    public string PasswordHash { get; private set; } = null!;

    public CustomerRole Role { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyCollection<Account> Accounts => _accounts;

    public bool CanSignIn => IsActive && Role != CustomerRole.System;

    public static Customer Open(
        string firstName,
        string lastName,
        string email,
        string passwordHash,
        CustomerRole role,
        DateTimeOffset createdAt)
    {
        if (role is not (CustomerRole.Customer or CustomerRole.BackOffice))
        {
            throw new DomainException(
                "role_invalid",
                "Müşteri Customer veya BackOffice rolüyle açılır. Sistem kasası OpenSystem ile açılır.");
        }

        return new Customer
        {
            Id = Guid.NewGuid(),
            FirstName = RequireName(firstName, "Ad"),
            LastName = RequireName(lastName, "Soyad"),
            Email = NormalizeEmail(email),
            PasswordHash = RequirePasswordHash(passwordHash),
            Role = role,
            IsActive = true,
            CreatedAt = createdAt,
        };
    }

    public static Customer OpenSystem(DateTimeOffset createdAt)
    {
        return new Customer
        {
            Id = Guid.NewGuid(),
            FirstName = "Sistem",
            LastName = "Kasa",
            Email = SystemEmail,
            PasswordHash = SystemPasswordPlaceholder,
            Role = CustomerRole.System,
            IsActive = true,
            CreatedAt = createdAt,
        };
    }

    public void Rename(string firstName, string lastName)
    {
        EnsureNotSystem("Sistem kasasının adı değiştirilemez.");
        FirstName = RequireName(firstName, "Ad");
        LastName = RequireName(lastName, "Soyad");
    }

    public void Deactivate()
    {
        EnsureNotSystem("Sistem kasası pasife alınamaz.");
        IsActive = false;
    }

    public void Activate()
    {
        EnsureNotSystem("Sistem kasasının durumu değiştirilemez.");
        IsActive = true;
    }

    public string MaskedName()
    {
        var initial = LastName.Length == 0 ? string.Empty : char.ToUpperInvariant(LastName[0]).ToString();
        return $"{FirstName} {initial}.";
    }

    private void EnsureNotSystem(string message)
    {
        if (Role == CustomerRole.System)
        {
            throw new DomainException("system_customer_protected", message);
        }
    }

    private static string RequireName(string value, string label)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException("name_required", $"{label} boş olamaz.");
        }

        var trimmed = value.Trim();
        if (trimmed.Length > FieldLengths.PersonName)
        {
            throw new DomainException("name_too_long", $"{label} en fazla {FieldLengths.PersonName} karakter olabilir.");
        }

        return trimmed;
    }

    public static string NormalizeEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new DomainException("email_required", "E-posta boş olamaz.");
        }

        var normalized = email.Trim().ToLowerInvariant();
        if (normalized.Length > FieldLengths.Email)
        {
            throw new DomainException("email_too_long", "E-posta çok uzun.");
        }

        var at = normalized.IndexOf('@');
        if (at <= 0 || at != normalized.LastIndexOf('@') || at >= normalized.Length - 1 || normalized.Contains(' '))
        {
            throw new DomainException("email_invalid", "E-posta adresi geçersiz.");
        }

        return normalized;
    }

    private static string RequirePasswordHash(string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
        {
            throw new DomainException("password_hash_required", "Parola özeti boş olamaz.");
        }

        var trimmed = passwordHash.Trim();
        if (trimmed.Length > FieldLengths.PasswordHash)
        {
            throw new DomainException("password_hash_too_long", "Parola özeti çok uzun.");
        }

        return trimmed;
    }
}
