using DiplomaGit.Application.Contracts.Documents.Requests;
using FluentValidation;

namespace DiplomaGit.Application.Documents.Validation;

public sealed class CreateCommentReplyRequestValidator : AbstractValidator<CreateCommentReplyRequest>
{
    public CreateCommentReplyRequestValidator()
    {
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.Text).NotEmpty().MaximumLength(4000);
    }
}

public sealed class GetCommentRepliesRequestValidator : AbstractValidator<GetCommentRepliesRequest>
{
    public GetCommentRepliesRequestValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, 100000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}
