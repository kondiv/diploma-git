using DiplomaGit.Application.Contracts.Groups.Requests;
using FluentValidation;

namespace DiplomaGit.Application.Groups.Validation;

public sealed class DeleteGroupRequestValidator : AbstractValidator<DeleteGroupRequest>
{
    public DeleteGroupRequestValidator()
    {
        RuleFor(request => request.ConfirmationName)
            .NotEmpty()
            .WithErrorCode("Groups.ConfirmationName");
    }
}
