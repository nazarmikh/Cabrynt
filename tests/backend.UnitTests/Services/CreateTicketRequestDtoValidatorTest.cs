using Project.DTOs;
using Project.Enums;

namespace backend.UnitTests.Services;

public class CreateTicketRequestDtoValidatorTest
{
    private readonly CreateTicketRequestDtoValidator _validator = new();

    [Fact]
    public void Validate_ReturnsMaxLengthMessage_WhenSubjectExceedsLimit()
    {
        var result = _validator.Validate(new CreateTicketRequestDto
        {
            Subject = new string('a', 201),
            Description = "Valid description",
            TicketPriority = TicketPriority.Medium
        });

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors, e => e.PropertyName == nameof(CreateTicketRequestDto.Subject));
        Assert.Contains("200", error.ErrorMessage);
        Assert.DoesNotContain("required", error.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Validate_ReturnsRequiredMessage_WhenDescriptionIsEmpty()
    {
        var result = _validator.Validate(new CreateTicketRequestDto
        {
            Subject = "Valid subject",
            Description = "",
            TicketPriority = TicketPriority.Low
        });

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors, e => e.PropertyName == nameof(CreateTicketRequestDto.Description));
        Assert.Contains("required", error.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }
}
