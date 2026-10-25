using System.Globalization;
using System.Text.RegularExpressions;

namespace DiplomaGit.Domain.Documents;

public static partial class DocumentDefinitionValidator
{
    private static void ValidateSectionOverrides(IReadOnlyCollection<SectionStyleOverrideDefinition>? overrides)
    {
        if (overrides is null)
            throw new ArgumentException("sectionOverrides обязателен.");
        var kinds = new HashSet<DocumentSectionKind>();
        foreach (var section in overrides)
        {
            if (section is null)
                throw new ArgumentException("Переопределение раздела не может быть null.");
            EnsureEnum(section.SectionKind, nameof(section.SectionKind));
            if (!kinds.Add(section.SectionKind))
                throw new ArgumentException($"Переопределение раздела {section.SectionKind} задано несколько раз.");
            ValidatePageOverride(section.Page);
            ValidateHeaderFooterOverride(section.HeaderFooter);
            ValidatePageNumberingOverride(section.PageNumbering);
            if (section.DefaultHeadingBlock is { } heading)
                EnsureEnum(heading, nameof(section.DefaultHeadingBlock));

            var blockKinds = new HashSet<SemanticBlockKind>();
            foreach (var block in section.BlockStyles ?? throw new ArgumentException("sectionOverride.blockStyles обязателен."))
            {
                EnsureEnum(block.Kind, nameof(block.Kind));
                if (!blockKinds.Add(block.Kind))
                    throw new ArgumentException($"Стиль блока {block.Kind} повторяется в разделе {section.SectionKind}.");
                ValidateParagraphOverride(block.Paragraph, $"sectionOverrides.{section.SectionKind}.{block.Kind}");
            }
        }
    }

    private static void ValidatePageOverride(PageLayoutOverrideDefinition? page)
    {
        if (page is null)
            return;
        if (page.Size is { } size) EnsureEnum(size, nameof(page.Size));
        if (page.Orientation is { } orientation) EnsureEnum(orientation, nameof(page.Orientation));
        if (page.VerticalAlignment is { } vertical) EnsureEnum(vertical, nameof(page.VerticalAlignment));
        ValidateOptionalMillimeters(page.MarginLeftMm, nameof(page.MarginLeftMm), 100);
        ValidateOptionalMillimeters(page.MarginRightMm, nameof(page.MarginRightMm), 100);
        ValidateOptionalMillimeters(page.MarginTopMm, nameof(page.MarginTopMm), 100);
        ValidateOptionalMillimeters(page.MarginBottomMm, nameof(page.MarginBottomMm), 100);
        ValidateOptionalMillimeters(page.GutterMm, nameof(page.GutterMm), 50);
    }

    private static void ValidateHeaderFooterOverride(HeaderFooterOverrideDefinition? value)
    {
        if (value is null)
            return;
        EnsureOptionalTextLength(value.HeaderText, nameof(value.HeaderText));
        EnsureOptionalTextLength(value.FooterText, nameof(value.FooterText));
        ValidateOptionalMillimeters(value.HeaderDistanceMm, nameof(value.HeaderDistanceMm), 100);
        ValidateOptionalMillimeters(value.FooterDistanceMm, nameof(value.FooterDistanceMm), 100);
    }

    private static void ValidatePageNumberingOverride(PageNumberingOverrideDefinition? value)
    {
        if (value is null)
            return;
        if (value.FirstNumberedPage is < 1 or > 999999)
            throw new ArgumentException("Первая нумеруемая страница должна быть от 1 до 999999.");
        if (value.StartAt is < 1 or > 999999)
            throw new ArgumentOutOfRangeException(nameof(value));
        if (value.Format is { } format) EnsureEnum(format, nameof(value.Format));
        if (value.Position is { } position) EnsureEnum(position, nameof(value.Position));
    }

    private static void ValidateParagraphOverride(ParagraphStyleOverrideDefinition? style, string name)
    {
        if (style is null)
            throw new ArgumentException("Переопределение абзаца обязательно.", name);
        if (style.FontFamily is not null) EnsureText(style.FontFamily, name);
        if (style.FontSizePt is < 6 or > 72) throw new ArgumentOutOfRangeException(name);
        if (style.Color is not null) ValidateColor(style.Color, name);
        if (style.TextTransform is { } transform) EnsureEnum(transform, name);
        if (style.Alignment is { } alignment) EnsureEnum(alignment, name);
        if (style.CharacterSpacingPt is < -5 or > 20) throw new ArgumentOutOfRangeException(name);
        if (style.CharacterScalePercent is < 50 or > 200) throw new ArgumentOutOfRangeException(name);
        if (style.LineSpacing is not null) ValidateLineSpacing(style.LineSpacing, name);
        if (style.Advanced is not null) ValidateAdvanced(style.Advanced);
        ValidateOptionalSignedMillimeters(style.FirstLineIndentMm, name, -50, 100);
        ValidateOptionalSignedMillimeters(style.LeftIndentMm, name, -50, 100);
        ValidateOptionalSignedMillimeters(style.RightIndentMm, name, -50, 100);
        ValidateOptionalMillimeters(style.SpaceBeforeMm, name, 100);
        ValidateOptionalMillimeters(style.SpaceAfterMm, name, 100);
    }
}
