using FinTransfer.Domain;
using FluentValidation;

namespace FinTransfer.Application.Auth;

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(request => request.Email)
            .NotEmpty()
            .WithMessage("E-posta boş olamaz.")
            .MaximumLength(FieldLengths.Email);

        RuleFor(request => request.Password)
            .NotEmpty()
            .WithMessage("Parola boş olamaz.")
            .MaximumLength(100);
    }
}
