using DiplomaGit.Application.Contracts.Groups.Requests;
using FluentValidation;

namespace DiplomaGit.Application.Groups.Validation;

public sealed class TransferGroupAdministrationRequestValidator
    : AbstractValidator<TransferGroupAdministrationRequest>
{
    public TransferGroupAdministrationRequestValidator()
    {
        RuleFor(request => request.TargetUserId)
            .NotEmpty()
            .WithErrorCode("Groups.TargetUserId");
    }
}
