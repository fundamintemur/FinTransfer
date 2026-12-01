using System.Globalization;
using FinTransfer.Domain;
using FluentValidation;

namespace FinTransfer.Application.Transactions;

public sealed class DepositRequestValidator : AbstractValidator<DepositRequest>
{
    public DepositRequestValidator()
    {
        RuleFor(request => request.AccountId).NotEmpty().WithMessage("Hesap kimliği zorunludur.");
        RuleFor(request => request.Amount).Must(MoneyInput.IsPositive).WithMessage("Tutar sıfırdan büyük olmalı ve en fazla iki kuruş basamağı taşımalıdır.");
    }
}

public sealed class WithdrawRequestValidator : AbstractValidator<WithdrawRequest>
{
    public WithdrawRequestValidator()
    {
        RuleFor(request => request.AccountId).NotEmpty().WithMessage("Hesap kimliği zorunludur.");
        RuleFor(request => request.Amount).Must(MoneyInput.IsPositive).WithMessage("Tutar sıfırdan büyük olmalı ve en fazla iki kuruş basamağı taşımalıdır.");
    }
}

public sealed class TransferRequestValidator : AbstractValidator<TransferRequest>
{
    public TransferRequestValidator()
    {
        RuleFor(request => request.SourceAccountId).NotEmpty().WithMessage("Kaynak hesap zorunludur.");
        RuleFor(request => request.Amount).Must(MoneyInput.IsPositive).WithMessage("Tutar sıfırdan büyük olmalı ve en fazla iki kuruş basamağı taşımalıdır.");
        RuleFor(request => request)
            .Must(request => request.DestinationAccountId is not null || !string.IsNullOrWhiteSpace(request.DestinationAccountNumber))
            .WithMessage("Hedef hesap kimliği veya hesap numarası zorunludur.");
        RuleFor(request => request.DestinationAccountId)
            .Must(id => id != Guid.Empty)
            .When(request => request.DestinationAccountId is not null)
            .WithMessage("Hedef hesap kimliği boş olamaz.");
    }
}

public static class MoneyInput
{
    public static bool IsPositive(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        if (!decimal.TryParse(raw, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount))
        {
            return false;
        }

        return amount > 0
            && amount <= Money.MaxAmount
            && decimal.Round(amount, Money.Scale) == amount;
    }

    public static decimal Parse(string raw)
    {
        return decimal.Parse(raw, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
    }
}
