using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Domain.Documents;
using FluentValidation;
using System.Linq.Expressions;

namespace DiplomaGit.Application.Documents.Validation;

internal sealed class DocumentStyleRequestValidator<TRequest> : AbstractValidator<TRequest>
{
    public DocumentStyleRequestValidator(
        Expression<Func<TRequest, string>> name,
        Expression<Func<TRequest, DocumentStyleDefinition>> definition)
    {
        RuleFor(name)
            .NotEmpty()
            .MaximumLength(DocumentConstraints.DefinitionNameMaxLength)
            .WithErrorCode("Documents.StyleName");

        RuleFor(definition)
            .NotNull()
            .Custom((value, context) =>
            {
                if (value is null)
                    return;

                try
                {
                    DocumentDefinitionValidator.Validate(value);
                }
                catch (ArgumentException exception)
                {
                    context.AddFailure("Documents.StyleDefinition", exception.Message);
                }
            });
    }
}
