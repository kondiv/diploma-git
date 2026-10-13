using DiplomaGit.Application.Contracts.Notifications.Requests;
using FluentValidation;

namespace DiplomaGit.Application.Collaboration.Validation;

public sealed class GetNotificationsRequestValidator : AbstractValidator<GetNotificationsRequest>
{
    public GetNotificationsRequestValidator()
    {
        RuleFor(request => request.Page).GreaterThanOrEqualTo(1);
        RuleFor(request => request.PageSize).InclusiveBetween(1, 100);
        RuleFor(request => request)
            .Must(request => (long)(request.Page - 1) * request.PageSize <= int.MaxValue)
            .WithMessage("Смещение страницы не должно превышать Int32.");
    }
}
