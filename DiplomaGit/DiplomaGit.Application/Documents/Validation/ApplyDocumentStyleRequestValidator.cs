using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Domain.Documents;
using FluentValidation;
using System.Linq.Expressions;

namespace DiplomaGit.Application.Documents.Validation;

public sealed class ApplyDocumentStyleRequestValidator
    : AbstractValidator<ApplyDocumentStyleRequest>
{
    public ApplyDocumentStyleRequestValidator()
    {
        RuleFor(request => request.StyleId)
            .NotEmpty()
            .WithErrorCode("Documents.StyleId");
    }
}
