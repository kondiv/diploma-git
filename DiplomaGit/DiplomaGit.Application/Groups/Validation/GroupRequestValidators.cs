using DiplomaGit.Application.Contracts.Groups.Requests;
using DiplomaGit.Domain.Groups;
using FluentValidation;

namespace DiplomaGit.Application.Groups.Validation;

public sealed class CreateGroupRequestValidator : AbstractValidator<CreateGroupRequest>
{
    public CreateGroupRequestValidator()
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

public sealed class GetGroupsRequestValidator : AbstractValidator<GetGroupsRequest>
{
    public GetGroupsRequestValidator()
    {
        RuleFor(request => request.Page)
            .GreaterThanOrEqualTo(1)
            .WithErrorCode("Groups.Page");

        RuleFor(request => request.PageSize)
            .InclusiveBetween(1, 100)
            .WithErrorCode("Groups.PageSize");

        RuleFor(request => request)
            .Must(request => (long)(request.Page - 1) * request.PageSize <= int.MaxValue)
            .WithMessage("Смещение страницы не должно превышать Int32.")
            .WithErrorCode("Groups.Pagination");
    }
}

public sealed class DeleteGroupRequestValidator : AbstractValidator<DeleteGroupRequest>
{
    public DeleteGroupRequestValidator()
    {
        RuleFor(request => request.ConfirmationName)
            .NotEmpty()
            .WithErrorCode("Groups.ConfirmationName");
    }
}

public sealed class AddGroupMemberRequestValidator : AbstractValidator<AddGroupMemberRequest>
{
    public AddGroupMemberRequestValidator()
    {
        RuleFor(request => request.UserId)
            .NotEmpty()
            .WithErrorCode("Groups.UserId");
    }
}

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
