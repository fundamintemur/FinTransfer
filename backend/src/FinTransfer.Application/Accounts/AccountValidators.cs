using FinTransfer.Domain;
using FinTransfer.Domain.Enums;
using FluentValidation;

namespace FinTransfer.Application.Accounts;

public sealed class CreateAccountRequestValidator : AbstractValidator<CreateAccountRequest>
{
    public CreateAccountRequestValidator()
    {
        RuleFor(request => request.Name)
            .NotEmpty().WithMessage("Hesap adı boş olamaz.")
            .MaximumLength(FieldLengths.AccountName);

        RuleFor(request => request.CustomerId)
            .Must(id => id != Guid.Empty)
            .When(request => request.CustomerId is not null)
            .WithMessage("Müşteri kimliği boş olamaz.");
    }
}

public sealed class ChangeAccountStatusRequestValidator : AbstractValidator<ChangeAccountStatusRequest>
{
    public ChangeAccountStatusRequestValidator()
    {
        RuleFor(request => request.Status)
            .NotEmpty().WithMessage("Hesap durumu boş olamaz.")
            .Must(status => Enum.TryParse<AccountStatus>(status, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed))
            .WithMessage("Hesap durumu Active veya Passive olmalıdır.");
    }
}
