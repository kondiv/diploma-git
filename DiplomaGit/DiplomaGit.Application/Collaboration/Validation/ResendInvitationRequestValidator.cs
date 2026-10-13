using DiplomaGit.Application.Contracts.Invitations.Requests;
using DiplomaGit.Domain.Groups;
using FluentValidation;

namespace DiplomaGit.Application.Collaboration.Validation;

public sealed class ResendInvitationRequestValidator : AbstractValidator<ResendInvitationRequest>
{
    public ResendInvitationRequestValidator()
    {
        RuleFor(request => request.Lifetime)
            .Must(GroupInvitation.IsValidLifetime)
            .WithMessage("Срок должен составлять от 1 до 30 дней либо быть null для бессрочного приглашения.")
            .WithErrorCode("Invitations.Lifetime");
    }
}
