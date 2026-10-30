// Преобразует содержимое редактора в DOCX и обратно, выбирая режим импорта.
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Documents;
using DiplomaGit.Domain.Documents;
using ErrorOr;
using OfficeIMO;
using OfficeIMO.Word;

namespace DiplomaGit.Infrastructure.Documents;

public sealed class OfficeImoDocumentContentCodec : IDocumentContentCodec
{
    public ErrorOr<ImportedDocument> ApplyImportedStyle(
        ImportedDocument document,
        DocumentStyleDefinition style)
    {
        try
        {
            if (document.IsNative)
            {
                var content = Read(document.Content);
                if (content.IsError)
                {
                    return content.Errors;
                }

                var encoded = Write(content.Value, style);
                if (encoded.IsError)
                {
                    return encoded.Errors;
                }

                return document with
                {
                    Content = encoded.Value,
                    Definition = style
                };
            }

            // Берём размеры страницы из того же генератора, что используется обычными документами.
            var template = Write(new DocumentContent
            {
                Blocks =
                [
                    new DocumentBlock
                    {
                        Type = DocumentBlockType.Paragraph,
                        Text = string.Empty
                    }
                ]
            }, style);
            if (template.IsError)
            {
                return template.Errors;
            }

            var formatted = ImportedDocx.ApplyStyle(document.Content, style, template.Value);
            return document with
            {
                Content = formatted,
                Definition = style
            };
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return DocumentErrors.UnsupportedImportedEdit;
        }
    }


    public ErrorOr<ImportedDocument> Import(byte[] content)
    {
        try
        {
            return ImportedDocx.Prepare(content);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return DocumentErrors.InvalidImport;
        }
    }

    public ErrorOr<byte[]> UpdateImported(byte[] original, DocumentContent content)
    {
        try
        {
            return ImportedDocx.Update(original, content);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return DocumentErrors.UnsupportedImportedEdit;
        }
    }

    public ErrorOr<byte[]> Write(
        DocumentContent content,
        DocumentStyleDefinition? style = null)
    {
        try
        {
            style ??= DocumentStyleDefinition.Gost7322017();
            using var document = WordDocument.Create();
            if (style is not null)
                ApplyDocumentLayout(document, style.Layout);

            foreach (var block in content.Blocks)
            {
                var paragraph = document.AddParagraph(block.Text);
                paragraph.Style = block.Type switch
                {
                    DocumentBlockType.Paragraph => WordParagraphStyles.Normal,
                    DocumentBlockType.StructuralHeading => WordParagraphStyles.Heading1,
                    DocumentBlockType.Heading1 => WordParagraphStyles.Heading1,
                    DocumentBlockType.Heading2 => WordParagraphStyles.Heading2,
                    DocumentBlockType.Heading3 => WordParagraphStyles.Heading3,
                    DocumentBlockType.Heading4 => WordParagraphStyles.Heading4,
                    _ when Enum.IsDefined(block.Type) => WordParagraphStyles.Normal,
                    _ => throw new ArgumentOutOfRangeException(nameof(content))
                };

                if (style is not null)
                {
                    var paragraphStyle = WordDocumentFormatting.GetBlockStyle(style, block.Type).Paragraph;
                    ApplyParagraphStyle(paragraph, paragraphStyle);
                }
            }

            return WordDocumentFormatting.Write(document.ToBytes(), content, style);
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
            return ImportedDocx.IsImported(content)
                ? ImportedDocx.Read(content)
                : WordDocumentFormatting.Read(content);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return DocumentErrors.InvalidStoredContent;
        }
    }

    private static void ApplyDocumentLayout(
        WordDocument document,
        DocumentLayoutDefinition layout)
    {
        var section = document.Sections[0];
        var page = layout.Page;
        document.Settings.Language = layout.DefaultLanguageTag;
        document.Settings.MirrorMargins = page.MirrorMargins;
        section.PageSettings.PageSize = page.Size == PageSize.A3
            ? WordPageSize.A3
            : WordPageSize.A4;
        section.PageSettings.Orientation = page.Orientation == PageOrientation.Landscape
            ? OfficePageOrientation.Landscape
            : OfficePageOrientation.Portrait;
        section.Margins.LeftCentimeters = (double)(page.MarginLeftMm / 10m);
        section.Margins.RightCentimeters = (double)(page.MarginRightMm / 10m);
        section.Margins.TopCentimeters = (double)(page.MarginTopMm / 10m);
        section.Margins.BottomCentimeters = (double)(page.MarginBottomMm / 10m);
        section.Margins.Gutter = (uint)MillimetersToTwips(page.GutterMm);
        section.ColumnCount = page.Columns.Count;
        section.ColumnsSpace = MillimetersToTwips(page.Columns.SpacingMm);
        section.HasColumnSeparator = page.Columns.Separator;

        ApplyHeadersAndFooters(document, section, layout.HeaderFooter);
        ApplyPageNumbering(section, layout.PageNumbering);
    }

    private static void ApplyHeadersAndFooters(
        WordDocument document,
        WordSection section,
        HeaderFooterDefinition settings)
    {
        section.DifferentFirstPage = settings.DifferentFirstPage;
        section.DifferentOddAndEvenPages = settings.DifferentOddAndEvenPages;
        document.DifferentOddAndEvenPages = settings.DifferentOddAndEvenPages;
        section.Margins.HeaderDistance = (uint)MillimetersToTwips(settings.HeaderDistanceMm);
        section.Margins.FooterDistance = (uint)MillimetersToTwips(settings.FooterDistanceMm);

        AddHeaderFooterContent(section, WordHeaderFooterType.Default, settings.Header, settings.Footer);
        if (settings.DifferentOddAndEvenPages)
            AddHeaderFooterContent(section, WordHeaderFooterType.Even,
                settings.EvenPageHeader ?? settings.Header, settings.EvenPageFooter ?? settings.Footer);
        if (settings.DifferentFirstPage)
            AddHeaderFooterContent(section, WordHeaderFooterType.First,
                settings.FirstPageHeader ?? HeaderFooterContentDefinition.Empty,
                settings.FirstPageFooter ?? HeaderFooterContentDefinition.Empty);
    }

    private static void AddHeaderFooterContent(WordSection section, WordHeaderFooterType type,
        HeaderFooterContentDefinition header, HeaderFooterContentDefinition footer)
    {
        if (header.Enabled)
        {
            var paragraph = section
                .GetOrCreateHeader(type)
                .AddParagraph(header.Text);
            ApplyParagraphStyle(paragraph, header.Paragraph);
            paragraph.ParagraphAlignment = MapAlignment(header.Alignment);
        }

        if (footer.Enabled)
        {
            var paragraph = section
                .GetOrCreateFooter(type)
                .AddParagraph(footer.Text);
            ApplyParagraphStyle(paragraph, footer.Paragraph);
            paragraph.ParagraphAlignment = MapAlignment(footer.Alignment);
        }
    }

    private static void ApplyPageNumbering(WordSection section, PageNumberingDefinition settings)
    {
        if (!settings.Enabled)
            return;

        section.DifferentFirstPage = section.DifferentFirstPage || !settings.ShowOnFirstPage;
        section.AddPageNumbering(settings.FirstNumberedPage > 1 ? 1 : settings.StartAt,
            MapPageNumberFormat(settings.Format));
        var inHeader = settings.Position is PageNumberPosition.TopLeft
            or PageNumberPosition.TopCenter
            or PageNumberPosition.TopRight;
        List<WordHeaderFooterType> types = [WordHeaderFooterType.Default];
        if (section.DifferentOddAndEvenPages)
            types.Add(WordHeaderFooterType.Even);
        if (section.DifferentFirstPage && settings.ShowOnFirstPage)
            types.Add(WordHeaderFooterType.First);
        foreach (var type in types)
        {
            var container = inHeader
                ? (WordHeaderFooter)section.GetOrCreateHeader(type)
                : section.GetOrCreateFooter(type);
            var pageNumber = container.AddParagraph(settings.Prefix);
            pageNumber.AddPageNumber();
            pageNumber.AddText(settings.Suffix);
            pageNumber.ParagraphAlignment = settings.Position switch
            {
                PageNumberPosition.TopLeft or PageNumberPosition.BottomLeft => WordParagraphAlignment.Left,
                PageNumberPosition.TopRight or PageNumberPosition.BottomRight => WordParagraphAlignment.Right,
                _ => WordParagraphAlignment.Center
            };
        }
    }

    private static void ApplyParagraphStyle(
        WordParagraph paragraph,
        ParagraphStyleDefinition style)
    {
        paragraph.FontFamily = style.FontFamily;
        paragraph.FontSizePoints = (double)style.FontSizePt;
        paragraph.Spacing = (int)Math.Round(style.CharacterSpacingPt * 20m, MidpointRounding.AwayFromZero);
        paragraph.ColorHex = style.Color.TrimStart('#');
        paragraph.Bold = style.Bold;
        paragraph.Italic = style.Italic;
        paragraph.Underline = style.Underline
            ? WordUnderlineStyle.Single
            : WordUnderlineStyle.None;
        paragraph.Strike = style.StrikeThrough;
        paragraph.CapsStyle = style.TextTransform switch
        {
            TextTransform.Uppercase => WordCapsStyle.Caps,
            _ when style.SmallCaps => WordCapsStyle.SmallCaps,
            _ => WordCapsStyle.None
        };
        paragraph.ParagraphAlignment = MapAlignment(style.Alignment);
        ApplyLineSpacing(paragraph, style.LineSpacing);
        paragraph.IndentationFirstLinePoints = MillimetersToPoints(style.FirstLineIndentMm);
        paragraph.IndentationBeforePoints = MillimetersToPoints(style.LeftIndentMm);
        paragraph.IndentationAfterPoints = MillimetersToPoints(style.RightIndentMm);
        paragraph.LineSpacingBeforePoints = MillimetersToPoints(style.SpaceBeforeMm);
        paragraph.LineSpacingAfterPoints = MillimetersToPoints(style.SpaceAfterMm);
        paragraph.PageBreakBefore = style.PageBreakBefore;
        paragraph.KeepWithNext = style.KeepWithNext;
        paragraph.KeepLinesTogether = style.KeepLinesTogether;
        paragraph.AvoidWidowAndOrphan = style.WidowControl;
    }

    private static void ApplyLineSpacing(WordParagraph paragraph, LineSpacingDefinition spacing)
    {
        paragraph.LineSpacingRule = spacing.Mode switch
        {
            LineSpacingMode.Exact => WordLineSpacingRule.Exact,
            LineSpacingMode.AtLeast => WordLineSpacingRule.AtLeast,
            _ => WordLineSpacingRule.Auto
        };
        if (spacing.Mode == LineSpacingMode.Multiple)
            paragraph.LineSpacing = (int)(spacing.Value * 240m);
        else
            paragraph.LineSpacingPoints = (double)spacing.Value;
    }

    private static WordParagraphAlignment MapAlignment(TextAlignment alignment) => alignment switch
    {
        TextAlignment.Center => WordParagraphAlignment.Center,
        TextAlignment.Right => WordParagraphAlignment.Right,
        TextAlignment.Justify => WordParagraphAlignment.Both,
        _ => WordParagraphAlignment.Left
    };

    private static WordNumberFormat MapPageNumberFormat(PageNumberFormat format) => format switch
    {
        PageNumberFormat.UpperRoman => WordNumberFormat.UpperRoman,
        PageNumberFormat.LowerRoman => WordNumberFormat.LowerRoman,
        PageNumberFormat.UpperLetter => WordNumberFormat.UpperLetter,
        PageNumberFormat.LowerLetter => WordNumberFormat.LowerLetter,
        _ => WordNumberFormat.Decimal
    };

    private static double MillimetersToPoints(decimal millimeters) =>
        (double)(millimeters * 72m / 25.4m);

    private static int MillimetersToTwips(decimal millimeters) =>
        (int)Math.Round(millimeters * 1440m / 25.4m, MidpointRounding.AwayFromZero);
}
