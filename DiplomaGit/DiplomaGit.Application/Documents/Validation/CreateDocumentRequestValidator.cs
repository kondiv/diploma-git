using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Domain.Documents;
using FluentValidation;
using System.Linq.Expressions;

namespace DiplomaGit.Application.Documents.Validation;

public sealed class CreateDocumentRequestValidator : AbstractValidator<CreateDocumentRequest>
{
    public CreateDocumentRequestValidator()
    {
        RuleFor(request => request.TemplateId).NotEqual(Guid.Empty).When(request => request.TemplateId.HasValue);
        RuleFor(request => request.Title)
            .Must(IsValidTitle)
            .WithMessage($"Название должно содержать от 1 до {DocumentConstraints.TitleMaxLength} символов.")
            .WithErrorCode("Documents.Title");

        RuleFor(request => request.StyleId)
            .Must(styleId => styleId is null || styleId != Guid.Empty)
            .WithMessage("Идентификатор стиля не может быть пустым.")
            .WithErrorCode("Documents.StyleId");
    }

    private static bool IsValidTitle(string title) =>
        !string.IsNullOrWhiteSpace(title)
        && title.Trim().Length <= DocumentConstraints.TitleMaxLength;
}
