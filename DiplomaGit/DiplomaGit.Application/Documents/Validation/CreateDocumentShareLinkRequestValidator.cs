using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Domain.Documents;
using FluentValidation;
using System.Linq.Expressions;

namespace DiplomaGit.Application.Documents.Validation;

public sealed class CreateDocumentShareLinkRequestValidator
    : AbstractValidator<CreateDocumentShareLinkRequest>
{
    public CreateDocumentShareLinkRequestValidator()
    {
        RuleFor(request => request.Permission)
            .IsInEnum()
            .WithErrorCode("Documents.Permission");
    }
}
