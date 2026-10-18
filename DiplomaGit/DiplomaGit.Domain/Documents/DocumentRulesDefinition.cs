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

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record HeadingNumberingRulesDefinition
{
    public bool Enabled { get; init; }
    public int MaximumDepth { get; init; }
    public required string Separator { get; init; }
    public required string NumberSuffix { get; init; }
    public bool TrailingPeriod { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ObjectNumberingRulesDefinition
{
    public required CounterDefinition Figures { get; init; }
    public required CounterDefinition Tables { get; init; }
    public required CounterDefinition Formulas { get; init; }
    public bool RestartInAppendix { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CrossReferenceRulesDefinition
{
    public bool RequireFigureReferences { get; init; }
    public bool RequireTableReferences { get; init; }
    public bool RequireFormulaReferences { get; init; }
    public bool RequireAppendixReferences { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TableOfContentsRulesDefinition
{
    public bool AutoGenerate { get; init; }
    public int MinimumHeadingLevel { get; init; }
    public int MaximumHeadingLevel { get; init; }
    public bool IncludeStructuralHeadings { get; init; }
    public bool IncludePageNumbers { get; init; }
    public bool UseDotLeader { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record BibliographyRulesDefinition
{
    public required string DescriptionStandard { get; init; }
    public required string CitationStandard { get; init; }
    public BibliographyOrdering Ordering { get; init; }
    public required string CitationTemplate { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AppendixRulesDefinition
{
    public bool StartOnNewPage { get; init; }
    public bool RequireTextReference { get; init; }
    public required string DesignationSequence { get; init; }
    public bool RestartObjectNumbering { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FormattingControlRulesDefinition
{
    public ManualFormattingPolicy ManualFormatting { get; init; }
    public bool ValidateStructure { get; init; }
    public bool ValidateNumbering { get; init; }
    public bool ValidateCrossReferences { get; init; }
    public bool ValidateForbiddenHyphenationInHeadings { get; init; }
}

public enum BibliographyOrdering { FirstCitation, Alphabetical }

public enum ManualFormattingPolicy { Allow, Warn, Reject }
