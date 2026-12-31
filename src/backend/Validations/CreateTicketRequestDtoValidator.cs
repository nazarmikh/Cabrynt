using FluentValidation;

namespace Project.DTOs;

public class CreateTicketRequestDtoValidator : AbstractValidator<CreateTicketRequestDto>
{
    public CreateTicketRequestDtoValidator()
    {
        RuleFor(x => x.Subject)
            .NotEmpty()
            .WithMessage("Ticket subject is required.")
            .MaximumLength(200)
            .WithMessage("Ticket subject cannot exceed 200 characters.");

        RuleFor(x => x.Description)
            .NotEmpty()
            .WithMessage("Ticket description is required.")
            .MaximumLength(2000)
            .WithMessage("Ticket description cannot exceed 2000 characters.");

        RuleFor(x => x.TicketPriority)
            .IsInEnum()
            .WithMessage("Ticket priority is invalid.");
    }
}
