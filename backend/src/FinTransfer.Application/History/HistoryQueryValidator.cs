using System.Globalization;
using FinTransfer.Domain;
using FinTransfer.Domain.Enums;
using FluentValidation;

namespace FinTransfer.Application.History;

public sealed class HistoryQueryValidator : AbstractValidator<HistoryQuery>
{
    private static readonly string[] Sorts = ["createdAt", "amount"];
    private static readonly string[] Directions = ["asc", "desc"];

    public HistoryQueryValidator()
    {
        RuleFor(query => query)
            .Must(query => query.From is null || query.To is null || query.From <= query.To)
            .WithMessage("Başlangıç, bitişten sonra olamaz.");

        RuleFor(query => query.Page)
            .GreaterThanOrEqualTo(1)
            .When(query => query.Page is not null)
            .WithMessage("Sayfa 1'den küçük olamaz.");

        RuleFor(query => query.PageSize)
            .InclusiveBetween(1, 100)
            .When(query => query.PageSize is not null)
            .WithMessage("Sayfa boyutu 1 ile 100 arasında olmalıdır.");

        RuleFor(query => query.Sort)
            .Must(sort => sort is null || Sorts.Contains(sort))
            .WithMessage("Sıralama createdAt veya amount olmalıdır.");

        RuleFor(query => query.Direction)
            .Must(direction => direction is null || Directions.Contains(direction))
            .WithMessage("Yön asc veya desc olmalıdır.");

        RuleFor(query => query.Type)
            .Must(type => type is null || Enum.TryParse<TransactionType>(type, ignoreCase: false, out _))
            .WithMessage("İşlem tipi Deposit, Withdraw veya Transfer olmalıdır.");

        RuleFor(query => query.Status)
            .Must(status => status is null || Enum.TryParse<TransactionStatus>(status, ignoreCase: false, out _))
            .WithMessage("Durum Succeeded, Failed veya Pending olmalıdır.");

        RuleFor(query => query.MinAmount).Must(BeBound).WithMessage("Alt tutar geçersiz.");
        RuleFor(query => query.MaxAmount).Must(BeBound).WithMessage("Üst tutar geçersiz.");
        RuleFor(query => query)
            .Must(MinDoesNotExceedMax)
            .WithMessage("Alt tutar, üst tutardan büyük olamaz.");
    }

    internal static bool BeBound(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        if (!decimal.TryParse(raw, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount))
        {
            return false;
        }

        return amount >= 0 && amount <= Money.MaxAmount && decimal.Round(amount, Money.Scale) == amount;
    }

    internal static bool MinDoesNotExceedMax(HistoryQuery query)
    {
        if (!TryParse(query.MinAmount, out var min) || !TryParse(query.MaxAmount, out var max))
        {
            return true;
        }

        return min <= max;
    }

    public static bool TryParse(string? raw, out decimal amount)
    {
        amount = 0;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        return decimal.TryParse(raw, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out amount);
    }
}
