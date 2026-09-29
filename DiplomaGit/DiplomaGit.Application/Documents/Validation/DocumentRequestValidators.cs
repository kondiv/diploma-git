using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Domain.Documents;
using FluentValidation;
using System.Text.Json;

namespace DiplomaGit.Application.Documents.Validation;

public sealed class CreateDocumentRequestValidator : AbstractValidator<CreateDocumentRequest>
{
    public CreateDocumentRequestValidator()
    {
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

public sealed class UpdateDocumentRequestValidator : AbstractValidator<UpdateDocumentRequest>
{
    public UpdateDocumentRequestValidator()
    {
        RuleFor(request => request.Title)
            .Must(IsValidTitle)
            .WithMessage($"Название должно содержать от 1 до {DocumentConstraints.TitleMaxLength} символов.")
            .WithErrorCode("Documents.Title");

        RuleFor(request => request.StyleId)
            .Must(styleId => styleId is null || styleId != Guid.Empty)
            .WithMessage("Идентификатор стиля не может быть пустым.")
            .WithErrorCode("Documents.StyleId");

        RuleFor(request => request.Content)
            .Must(content => content.ValueKind == JsonValueKind.Object)
            .WithMessage("Содержимое документа должно быть JSON-объектом.")
            .WithErrorCode("Documents.Content");
    }

    private static bool IsValidTitle(string title) =>
        !string.IsNullOrWhiteSpace(title)
        && title.Trim().Length <= DocumentConstraints.TitleMaxLength;
}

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
