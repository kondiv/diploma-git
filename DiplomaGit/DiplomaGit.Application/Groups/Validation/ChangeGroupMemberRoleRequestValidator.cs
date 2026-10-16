using DiplomaGit.Application.Contracts.Groups.Requests;
using FluentValidation;

namespace DiplomaGit.Application.Groups.Validation;

public sealed class ChangeGroupMemberRoleRequestValidator
    : AbstractValidator<ChangeGroupMemberRoleRequest>
{
    public ChangeGroupMemberRoleRequestValidator()
    {
        RuleFor(request => request.Role)
            .IsInEnum()
            .WithErrorCode("Groups.Role");
    }
}
