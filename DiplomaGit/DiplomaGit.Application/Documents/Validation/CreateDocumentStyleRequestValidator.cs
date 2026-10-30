using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Domain.Documents;
using FluentValidation;
using System.Linq.Expressions;

namespace DiplomaGit.Application.Documents.Validation;

public sealed class CreateDocumentStyleRequestValidator
    : AbstractValidator<CreateDocumentStyleRequest>
{
    public CreateDocumentStyleRequestValidator()
    {
        Include(new DocumentStyleRequestValidator<CreateDocumentStyleRequest>(
            request => request.Name,
            request => request.Definition));
    }
}
