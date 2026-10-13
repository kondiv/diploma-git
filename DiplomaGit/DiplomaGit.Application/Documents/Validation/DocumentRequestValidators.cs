using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Domain.Documents;
using FluentValidation;
using System.Linq.Expressions;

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
            .WithErrorCode("Documents.Title")
            .When(request => request.Title is not null);

        RuleFor(request => request.StyleId)
            .Must(styleId => styleId is null || styleId != Guid.Empty)
            .WithMessage("Идентификатор стиля не может быть пустым.")
            .WithErrorCode("Documents.StyleId");

        RuleFor(request => request.Content)
            .NotNull()
            .WithMessage("Содержимое документа обязательно.")
            .WithErrorCode("Documents.Content");

        RuleFor(request => request.Content.Blocks)
            .Cascade(CascadeMode.Stop)
            .NotNull()
            .WithMessage("Список блоков документа обязателен.")
            .WithErrorCode("Documents.Content.Blocks")
            .Must(blocks => blocks.Count <= DocumentConstraints.ContentMaxBlocks)
            .WithMessage($"Документ может содержать не более {DocumentConstraints.ContentMaxBlocks} блоков.")
            .WithErrorCode("Documents.Content.Blocks")
            .When(request => request.Content is not null);

        RuleFor(request => request.Content.Blocks)
            .Must(blocks => blocks.Sum(block => block.Text?.Length ?? 0)
                <= DocumentConstraints.ContentMaxCharacters)
            .WithMessage($"Документ может содержать не более {DocumentConstraints.ContentMaxCharacters} символов.")
            .WithErrorCode("Documents.Content.Size")
            .When(request => request.Content?.Blocks is not null);

        RuleForEach(request => request.Content.Blocks)
            .NotNull()
            .WithMessage("Блок документа не может быть null.")
            .WithErrorCode("Documents.Content.Block")
            .When(request => request.Content?.Blocks is not null);

        RuleForEach(request => request.Content.Blocks).ChildRules(block =>
        {
            block.RuleFor(item => item.Type)
                .IsInEnum()
                .WithErrorCode("Documents.Content.BlockType");

            block.RuleFor(item => item.Text)
                .NotNull()
                .MaximumLength(DocumentConstraints.ContentBlockMaxLength)
                .WithErrorCode("Documents.Content.BlockText");
        }).When(request => request.Content?.Blocks is not null);
    }

    private static bool IsValidTitle(string? title) =>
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
