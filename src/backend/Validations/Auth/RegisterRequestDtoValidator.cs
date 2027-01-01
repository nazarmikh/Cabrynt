using FluentValidation;
namespace Project.Validators;

public class RegisterRequestDtoValidator : AbstractValidator<RegisterRequestDto>
{
    public RegisterRequestDtoValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(254);

        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(8)
            .MaximumLength(128)
            .Matches(@"[a-zA-Z]")
            .WithMessage("Password must contain at least one letter.")
            .Matches(@"\d")
            .WithMessage("Password must contain at least one number.");

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(254);

        RuleFor(x => x.HomeAddress)
            .NotEmpty()
            .MaximumLength(300);

        RuleFor(x => x.PreferredPaymentMethod)
            .IsInEnum();
    }
}
