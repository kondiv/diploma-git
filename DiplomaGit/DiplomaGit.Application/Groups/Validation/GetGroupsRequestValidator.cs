using DiplomaGit.Application.Contracts.Groups.Requests;
using FluentValidation;

namespace DiplomaGit.Application.Groups.Validation;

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
