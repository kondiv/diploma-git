using DiplomaGit.Application.Contracts.Groups.Requests;
using DiplomaGit.Domain.Groups;
using FluentValidation;

namespace DiplomaGit.Application.Groups.Validation;

public sealed class RenameGroupRequestValidator : AbstractValidator<RenameGroupRequest>
{
    public RenameGroupRequestValidator()
    {
        RuleFor(request => request.Name)
            .Must(IsValidGroupName)
            .WithMessage($"Название должно содержать от 1 до {GroupConstraints.NameMaxLength} символов.")
            .WithErrorCode("Groups.Name");
    }

    private static bool IsValidGroupName(string name) =>
        !string.IsNullOrWhiteSpace(name)
        && name.Trim().Length <= GroupConstraints.NameMaxLength;
}
