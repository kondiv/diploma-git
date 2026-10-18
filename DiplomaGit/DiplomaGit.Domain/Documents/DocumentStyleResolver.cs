namespace DiplomaGit.Domain.Documents;

/// <summary>Applies the overrides of a semantic document section to the base style.</summary>
public static class DocumentStyleResolver
{
    public static ResolvedSectionStyleDefinition Resolve(
        DocumentStyleDefinition style,
        DocumentSectionKind sectionKind)
    {
        var sectionOverride = style.SectionOverrides.SingleOrDefault(item => item.SectionKind == sectionKind);
        if (sectionOverride is null)
        {
            return new ResolvedSectionStyleDefinition
            {
                Layout = style.Layout
            };
        }

        return new ResolvedSectionStyleDefinition
        {
            Layout = ApplyLayout(style.Layout, sectionOverride),
            FirstBlockStartsOnNewPage = sectionOverride.FirstBlockStartsOnNewPage ?? false,
            DefaultHeadingBlock = sectionOverride.DefaultHeadingBlock,
            RestartObjectNumbering = sectionOverride.RestartObjectNumbering ?? false
        };
    }

    public static ParagraphStyleDefinition ResolveParagraph(
        DocumentStyleDefinition style,
        SemanticBlockKind blockKind,
        DocumentSectionKind? sectionKind = null)
    {
        var paragraph = style.BlockStyles.Get(blockKind).Paragraph;
        if (sectionKind is null)
            return paragraph;

        var paragraphOverride = style.SectionOverrides
            .SingleOrDefault(item => item.SectionKind == sectionKind)
            ?.BlockStyles
            .SingleOrDefault(item => item.Kind == blockKind)
            ?.Paragraph;

        return paragraphOverride is null
            ? paragraph
            : ApplyParagraph(paragraph, paragraphOverride);
    }

    private static DocumentLayoutDefinition ApplyLayout(
        DocumentLayoutDefinition layout,
        SectionStyleOverrideDefinition sectionOverride) => layout with
    {
        Page = ApplyPage(layout.Page, sectionOverride.Page),
        HeaderFooter = ApplyHeaderFooter(layout.HeaderFooter, sectionOverride.HeaderFooter),
        PageNumbering = ApplyPageNumbering(layout.PageNumbering, sectionOverride.PageNumbering)
    };

    private static PageLayoutDefinition ApplyPage(
        PageLayoutDefinition page,
        PageLayoutOverrideDefinition? value) => value is null
        ? page
        : page with
        {
            Size = value.Size ?? page.Size,
            Orientation = value.Orientation ?? page.Orientation,
            MarginLeftMm = value.MarginLeftMm ?? page.MarginLeftMm,
            MarginRightMm = value.MarginRightMm ?? page.MarginRightMm,
            MarginTopMm = value.MarginTopMm ?? page.MarginTopMm,
            MarginBottomMm = value.MarginBottomMm ?? page.MarginBottomMm,
            GutterMm = value.GutterMm ?? page.GutterMm,
            MirrorMargins = value.MirrorMargins ?? page.MirrorMargins,
            VerticalAlignment = value.VerticalAlignment ?? page.VerticalAlignment
        };

    private static HeaderFooterDefinition ApplyHeaderFooter(
        HeaderFooterDefinition headerFooter,
        HeaderFooterOverrideDefinition? value) => value is null
        ? headerFooter
        : headerFooter with
        {
            HeaderDistanceMm = value.HeaderDistanceMm ?? headerFooter.HeaderDistanceMm,
            FooterDistanceMm = value.FooterDistanceMm ?? headerFooter.FooterDistanceMm,
            DifferentFirstPage = value.DifferentFirstPage ?? headerFooter.DifferentFirstPage,
            DifferentOddAndEvenPages = value.DifferentOddAndEvenPages ?? headerFooter.DifferentOddAndEvenPages,
            Header = headerFooter.Header with
            {
                Enabled = value.HeaderEnabled ?? headerFooter.Header.Enabled,
                Text = value.HeaderText ?? headerFooter.Header.Text
            },
            Footer = headerFooter.Footer with
            {
                Enabled = value.FooterEnabled ?? headerFooter.Footer.Enabled,
                Text = value.FooterText ?? headerFooter.Footer.Text
            }
        };

    private static PageNumberingDefinition ApplyPageNumbering(
        PageNumberingDefinition pageNumbering,
        PageNumberingOverrideDefinition? value) => value is null
        ? pageNumbering
        : pageNumbering with
        {
            Enabled = value.ShowNumber ?? value.Enabled ?? pageNumbering.Enabled,
            StartAt = value.StartAt ?? pageNumbering.StartAt,
            Format = value.Format ?? pageNumbering.Format,
            Position = value.Position ?? pageNumbering.Position
        };

    private static ParagraphStyleDefinition ApplyParagraph(
        ParagraphStyleDefinition paragraph,
        ParagraphStyleOverrideDefinition value) => paragraph with
    {
        Advanced = value.Advanced ?? paragraph.Advanced,
        FontFamily = value.FontFamily ?? paragraph.FontFamily,
        FontSizePt = value.FontSizePt ?? paragraph.FontSizePt,
        Color = value.Color ?? paragraph.Color,
        Bold = value.Bold ?? paragraph.Bold,
        Italic = value.Italic ?? paragraph.Italic,
        Underline = value.Underline ?? paragraph.Underline,
        StrikeThrough = value.StrikeThrough ?? paragraph.StrikeThrough,
        SmallCaps = value.SmallCaps ?? paragraph.SmallCaps,
        TextTransform = value.TextTransform ?? paragraph.TextTransform,
        CharacterSpacingPt = value.CharacterSpacingPt ?? paragraph.CharacterSpacingPt,
        CharacterScalePercent = value.CharacterScalePercent ?? paragraph.CharacterScalePercent,
        Alignment = value.Alignment ?? paragraph.Alignment,
        LineSpacing = value.LineSpacing ?? paragraph.LineSpacing,
        FirstLineIndentMm = value.FirstLineIndentMm ?? paragraph.FirstLineIndentMm,
        LeftIndentMm = value.LeftIndentMm ?? paragraph.LeftIndentMm,
        RightIndentMm = value.RightIndentMm ?? paragraph.RightIndentMm,
        SpaceBeforeMm = value.SpaceBeforeMm ?? paragraph.SpaceBeforeMm,
        SpaceAfterMm = value.SpaceAfterMm ?? paragraph.SpaceAfterMm,
        PageBreakBefore = value.PageBreakBefore ?? paragraph.PageBreakBefore,
        KeepWithNext = value.KeepWithNext ?? paragraph.KeepWithNext,
        KeepLinesTogether = value.KeepLinesTogether ?? paragraph.KeepLinesTogether,
        WidowControl = value.WidowControl ?? paragraph.WidowControl,
        SuppressHyphenation = value.SuppressHyphenation ?? paragraph.SuppressHyphenation
    };
}

public sealed record ResolvedSectionStyleDefinition
{
    public required DocumentLayoutDefinition Layout { get; init; }
    public bool FirstBlockStartsOnNewPage { get; init; }
    public SemanticBlockKind? DefaultHeadingBlock { get; init; }
    public bool RestartObjectNumbering { get; init; }
}
