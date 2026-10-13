using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Documents;
using DiplomaGit.Domain.Documents;
using ErrorOr;
using OfficeIMO;
using OfficeIMO.Word;

namespace DiplomaGit.Infrastructure.Documents;

public sealed class OfficeImoDocumentContentCodec : IDocumentContentCodec
{
    public ErrorOr<byte[]> Write(
        DocumentContent content,
        DocumentStyleDefinition? style = null)
    {
        try
        {
            using var document = WordDocument.Create();
            if (style is not null)
                ApplyPageStyle(document, style.Page);

            foreach (var block in content.Blocks)
            {
                var paragraph = document.AddParagraph(block.Text);
                paragraph.Style = block.Type switch
                {
                    DocumentBlockType.Paragraph => WordParagraphStyles.Normal,
                    DocumentBlockType.Heading1 => WordParagraphStyles.Heading1,
                    DocumentBlockType.Heading2 => WordParagraphStyles.Heading2,
                    _ => throw new ArgumentOutOfRangeException(
                        nameof(content),
                        block.Type,
                        "Неизвестный тип блока документа.")
                };

                if (style is not null)
                {
                    var paragraphStyle = block.Type switch
                    {
                        DocumentBlockType.Heading1 => style.Heading1,
                        DocumentBlockType.Heading2 => style.Heading2,
                        _ => style.Body
                    };
                    ApplyParagraphStyle(paragraph, paragraphStyle);
                }
            }

            return document.ToBytes();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return DocumentErrors.InvalidStoredContent;
        }
    }

    public ErrorOr<DocumentContent> Read(byte[] content)
    {
        try
        {
            using var input = new MemoryStream(content, writable: false);
            using var document = WordDocument.Load(input);
            var blocks = document.Paragraphs
                .Select(paragraph => new DocumentBlock
                {
                    Type = paragraph.Style switch
                    {
                        WordParagraphStyles.Heading1 => DocumentBlockType.Heading1,
                        WordParagraphStyles.Heading2 => DocumentBlockType.Heading2,
                        _ => DocumentBlockType.Paragraph
                    },
                    Text = paragraph.Text
                })
                .ToArray();

            return new DocumentContent { Blocks = blocks };
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return DocumentErrors.InvalidStoredContent;
        }
    }

    private static void ApplyPageStyle(
        WordDocument document,
        PageLayoutDefinition style)
    {
        var section = document.Sections[0];
        section.PageSettings.PageSize = WordPageSize.A4;
        section.PageSettings.Orientation = style.Orientation == PageOrientation.Landscape
            ? OfficePageOrientation.Landscape
            : OfficePageOrientation.Portrait;
        section.Margins.LeftCentimeters = (double)(style.MarginLeftMm / 10m);
        section.Margins.RightCentimeters = (double)(style.MarginRightMm / 10m);
        section.Margins.TopCentimeters = (double)(style.MarginTopMm / 10m);
        section.Margins.BottomCentimeters = (double)(style.MarginBottomMm / 10m);
    }

    private static void ApplyParagraphStyle(
        WordParagraph paragraph,
        ParagraphStyleDefinition style)
    {
        paragraph.FontFamily = style.FontFamily;
        paragraph.FontSizePoints = (double)style.FontSizePt;
        paragraph.ColorHex = style.Color.TrimStart('#');
        paragraph.Bold = style.Bold;
        paragraph.Italic = style.Italic;
        paragraph.Underline = style.Underline
            ? WordUnderlineStyle.Single
            : WordUnderlineStyle.None;
        paragraph.ParagraphAlignment = style.Alignment switch
        {
            TextAlignment.Center => WordParagraphAlignment.Center,
            TextAlignment.Right => WordParagraphAlignment.Right,
            TextAlignment.Justify => WordParagraphAlignment.Both,
            _ => WordParagraphAlignment.Left
        };
        paragraph.LineSpacingRule = WordLineSpacingRule.Auto;
        paragraph.LineSpacing = (int)(style.LineSpacing * 240m);
        paragraph.IndentationFirstLinePoints = MillimetersToPoints(style.FirstLineIndentMm);
        paragraph.IndentationBeforePoints = MillimetersToPoints(style.LeftIndentMm);
        paragraph.IndentationAfterPoints = MillimetersToPoints(style.RightIndentMm);
        paragraph.LineSpacingBeforePoints = MillimetersToPoints(style.SpaceBeforeMm);
        paragraph.LineSpacingAfterPoints = MillimetersToPoints(style.SpaceAfterMm);
        paragraph.PageBreakBefore = style.PageBreakBefore;
        paragraph.KeepWithNext = style.KeepWithNext;
    }

    private static double MillimetersToPoints(decimal millimeters) =>
        (double)(millimeters * 72m / 25.4m);
}
