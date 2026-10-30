using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Domain.Documents;
using FluentValidation;

namespace DiplomaGit.Application.Documents.Validation;

public sealed class SaveDocumentTemplateRequestValidator : AbstractValidator<SaveDocumentTemplateRequest>
{
    public SaveDocumentTemplateRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(DocumentConstraints.DefinitionNameMaxLength);
        RuleFor(request => request.StyleId).NotEmpty();
        RuleFor(request => request.Structure).NotNull().Custom((definition, context) =>
        {
            if (definition is null) return;
            try { DocumentDefinitionValidator.Validate(definition); }
            catch (ArgumentException exception) { context.AddFailure("Structure", exception.Message); }
        });
    }
}
