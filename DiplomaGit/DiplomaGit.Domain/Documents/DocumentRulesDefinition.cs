using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DocumentRulesDefinition
{
    public required HeadingNumberingRulesDefinition HeadingNumbering { get; init; }
    public required ObjectNumberingRulesDefinition ObjectNumbering { get; init; }
    public required CrossReferenceRulesDefinition CrossReferences { get; init; }
    public required TableOfContentsRulesDefinition TableOfContents { get; init; }
    public required BibliographyRulesDefinition Bibliography { get; init; }
    public required AppendixRulesDefinition Appendices { get; init; }
    public required FormattingControlRulesDefinition FormattingControl { get; init; }

    public static DocumentRulesDefinition Gost7322017() => new()
    {
        HeadingNumbering = new HeadingNumberingRulesDefinition
        {
            Enabled = true,
            MaximumDepth = 4,
            Separator = ".",
            NumberSuffix = " ",
            TrailingPeriod = true
        },
        ObjectNumbering = new ObjectNumberingRulesDefinition
        {
            Figures = CounterDefinition.WithinSection,
            Tables = CounterDefinition.WithinSection,
            Formulas = CounterDefinition.WithinSection,
            RestartInAppendix = true
        },
        CrossReferences = new CrossReferenceRulesDefinition
        {
            RequireFigureReferences = true,
            RequireTableReferences = true,
            RequireAppendixReferences = true,
            RequireFormulaReferences = false
        },
        TableOfContents = new TableOfContentsRulesDefinition
        {
            AutoGenerate = true,
            MinimumHeadingLevel = 1,
            MaximumHeadingLevel = 4,
            IncludeStructuralHeadings = true,
            IncludePageNumbers = true,
            UseDotLeader = true
        },
        Bibliography = new BibliographyRulesDefinition
        {
            DescriptionStandard = "ГОСТ Р 7.0.100-2018",
            CitationStandard = "ГОСТ Р 7.0.5-2008",
            Ordering = BibliographyOrdering.FirstCitation,
            CitationTemplate = "[{number}]"
        },
        Appendices = new AppendixRulesDefinition
        {
            StartOnNewPage = true,
            RequireTextReference = true,
            DesignationSequence = "АБВГДЕЖИКЛМНПРСТУФХЦШЩЭЮЯ",
            RestartObjectNumbering = true
        },
        FormattingControl = new FormattingControlRulesDefinition
        {
            ManualFormatting = ManualFormattingPolicy.Warn,
            ValidateStructure = true,
            ValidateNumbering = true,
            ValidateCrossReferences = true,
            ValidateForbiddenHyphenationInHeadings = true
        }
    };
}
