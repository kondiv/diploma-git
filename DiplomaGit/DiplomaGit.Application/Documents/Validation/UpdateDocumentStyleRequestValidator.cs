using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Domain.Documents;
using FluentValidation;
using System.Linq.Expressions;

namespace DiplomaGit.Application.Documents.Validation;

public sealed class UpdateDocumentStyleRequestValidator
    : AbstractValidator<UpdateDocumentStyleRequest>
{
    public UpdateDocumentStyleRequestValidator()
    {
        Include(new DocumentStyleRequestValidator<UpdateDocumentStyleRequest>(
            request => request.Name,
            request => request.Definition));
    }
}
