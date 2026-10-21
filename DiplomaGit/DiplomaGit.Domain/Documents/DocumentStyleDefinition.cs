using System.Text.Json.Serialization;

using System.Text.Json;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DocumentStyleDefinition
{
    public const int CurrentSchemaVersion = 2;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public required DocumentLayoutDefinition Layout { get; init; }
    public required SemanticBlockStylesDefinition BlockStyles { get; init; }
    public required DocumentRulesDefinition Rules { get; init; }
    public InlineStylesDefinition InlineStyles { get; init; } = new();
    public IReadOnlyCollection<SectionStyleOverrideDefinition> SectionOverrides { get; init; } = [];

    /// <summary>Полный снимок schemaVersion 1, сохранённый миграцией без потери пользовательских полей.</summary>
    public JsonElement? LegacyConfiguration { get; init; }

    public static DocumentStyleDefinition Gost7322017()
    {
        var body = ParagraphStyleDefinition.Body();
        var heading = ParagraphStyleDefinition.Heading(pageBreakBefore: false);
        var compact = body with
        {
            FontSizePt = 12,
            LineSpacing = LineSpacingDefinition.SingleLine
        };

        return new DocumentStyleDefinition
        {
            Layout = DocumentLayoutDefinition.Gost7322017(),
            BlockStyles = SemanticBlockStylesDefinition.Gost7322017(body, heading, compact),
            Rules = DocumentRulesDefinition.Gost7322017(),
            SectionOverrides =
            [
                new SectionStyleOverrideDefinition
                {
                    SectionKind = DocumentSectionKind.TitlePage,
                    PageNumbering = new PageNumberingOverrideDefinition { ShowNumber = false }
                },
                new SectionStyleOverrideDefinition
                {
                    SectionKind = DocumentSectionKind.TableOfContents,
                    FirstBlockStartsOnNewPage = true
                },
                new SectionStyleOverrideDefinition
                {
                    SectionKind = DocumentSectionKind.Structural,
                    FirstBlockStartsOnNewPage = true,
                    DefaultHeadingBlock = SemanticBlockKind.StructuralHeading
                },
                new SectionStyleOverrideDefinition
                {
                    SectionKind = DocumentSectionKind.Chapter,
                    FirstBlockStartsOnNewPage = true,
                    DefaultHeadingBlock = SemanticBlockKind.Heading1
                },
                new SectionStyleOverrideDefinition
                {
                    SectionKind = DocumentSectionKind.Bibliography,
                    FirstBlockStartsOnNewPage = true,
                    DefaultHeadingBlock = SemanticBlockKind.StructuralHeading
                },
                new SectionStyleOverrideDefinition
                {
                    SectionKind = DocumentSectionKind.Appendix,
                    FirstBlockStartsOnNewPage = true,
                    DefaultHeadingBlock = SemanticBlockKind.AppendixLabel,
                    RestartObjectNumbering = true
                }
            ]
        };
    }
}
