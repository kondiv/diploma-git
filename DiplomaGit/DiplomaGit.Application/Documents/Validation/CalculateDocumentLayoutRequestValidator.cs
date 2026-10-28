// Применяет к расчёту страниц те же ограничения содержимого, что и к сохранению документа.
using DiplomaGit.Application.Contracts.Documents.Requests;
using FluentValidation;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Documents.Validation;

public sealed class CalculateDocumentLayoutRequestValidator
    : AbstractValidator<CalculateDocumentLayoutRequest>
{
    public CalculateDocumentLayoutRequestValidator()
    {
        var contentValidator = new UpdateDocumentRequestValidator(validateImageData: false);
        RuleFor(request => request).CustomAsync(async (request, context, cancellationToken) =>
        {
            var result = await contentValidator.ValidateAsync(
                new UpdateDocumentRequest { Content = request.Content },
                cancellationToken);
            foreach (var error in result.Errors)
            {
                context.AddFailure(error);
            }

            if (!result.IsValid)
            {
                return;
            }

            foreach (var block in request.Content.Blocks)
            {
                if (block.Table is { } table && (table.Rows is null || table.Rows.Count == 0
                    || table.Rows.Count > 2000 || table.Rows[0] is null
                    || table.Rows[0].Count is < 1 or > 128
                    || table.Rows.Any(row => row is null || row.Count != table.Rows[0].Count
                        || row.Any(cell => cell is null || cell.Length > 10000))))
                {
                    context.AddFailure("Content", "Недопустимая структура таблицы.");
                    continue;
                }

                if (block.Table?.CellFormatting?.Any(row => row is null) == true)
                {
                    context.AddFailure("Content", "Оформление строки таблицы отсутствует.");
                    continue;
                }

                if (block.Image is { } image && (image.WidthMm <= 0 || image.WidthMm > 10000
                    || image.HeightMm <= 0 || image.HeightMm > 10000))
                {
                    context.AddFailure("Content", "Недопустимые размеры изображения.");
                }

                foreach (var paragraph in Paragraphs(block))
                {
                    try
                    {
                        DocumentDefinitionValidator.ValidateParagraph(paragraph, "formatting");
                    }
                    catch (ArgumentException exception)
                    {
                        context.AddFailure("Content", exception.Message);
                    }
                }
            }
        });
    }

    private static IEnumerable<ParagraphStyleDefinition> Paragraphs(DocumentBlock block)
    {
        if (block.Formatting is not null) yield return block.Formatting;
        if (block.ImportedImageCaption?.Formatting is { } caption) yield return caption;
        foreach (var run in block.Runs ?? [])
        {
            if (run.Formatting is not null) yield return run.Formatting;
        }
        foreach (var row in block.Table?.CellFormatting ?? [])
        {
            if (row is null) continue;
            foreach (var cell in row) yield return cell;
        }
    }
}
