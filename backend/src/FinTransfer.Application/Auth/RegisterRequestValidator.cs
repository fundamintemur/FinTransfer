using FinTransfer.Domain;
using FluentValidation;

namespace FinTransfer.Application.Auth;

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(request => request.FirstName)
            .NotEmpty()
            .WithMessage("Ad boş olamaz.")
            .MaximumLength(FieldLengths.PersonName)
            .WithMessage($"Ad en fazla {FieldLengths.PersonName} karakter olabilir.");

        RuleFor(request => request.LastName)
            .NotEmpty()
            .WithMessage("Soyad boş olamaz.")
            .MaximumLength(FieldLengths.PersonName)
            .WithMessage($"Soyad en fazla {FieldLengths.PersonName} karakter olabilir.");

        RuleFor(request => request.Email)
            .NotEmpty()
            .WithMessage("E-posta boş olamaz.")
            .MaximumLength(FieldLengths.Email)
            .Must(email => email is not null && email.Contains('@') && !email.Contains(' '))
            .WithMessage("E-posta adresi geçersiz.");

        RuleFor(request => request.Password)
            .NotEmpty()
            .WithMessage("Parola boş olamaz.")
            .MinimumLength(10)
            .WithMessage("Parola en az 10 karakter olmalıdır.")
            .MaximumLength(100)
            .WithMessage("Parola en fazla 100 karakter olabilir.")
            .Must(password => password is not null && password.Any(char.IsLetter) && password.Any(char.IsDigit))
            .WithMessage("Parola en az bir harf ve bir rakam içermelidir.");
    }
}
