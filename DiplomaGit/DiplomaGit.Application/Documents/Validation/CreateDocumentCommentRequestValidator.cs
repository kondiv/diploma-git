using DiplomaGit.Application.Contracts.Documents.Requests;
using FluentValidation;

namespace DiplomaGit.Application.Documents.Validation;

public sealed class CreateDocumentCommentRequestValidator : AbstractValidator<CreateDocumentCommentRequest>
{
    public CreateDocumentCommentRequestValidator()
    {
        RuleFor(x => x.CommitSha).Matches("^[a-f0-9]{64}$");
        RuleFor(x => x.BlockId).NotEmpty();
        RuleFor(x => x.RangeStart).GreaterThanOrEqualTo(0);
        RuleFor(x => x.RangeEnd).GreaterThan(x => x.RangeStart);
        RuleFor(x => x.Text).NotEmpty().MaximumLength(4000);
    }
}
