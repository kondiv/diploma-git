using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

public enum SemanticBlockKind
{
    Body,
    StructuralHeading,
    Heading1,
    Heading2,
    Heading3,
    Heading4,
    UnorderedList,
    LetteredList,
    NumberedList,
    TocEntry1,
    TocEntry2,
    TocEntry3,
    TocEntry4,
    Figure,
    FigureCaption,
    Table,
    TableCaption,
    TableHeader,
    TableCell,
    Formula,
    FormulaExplanation,
    Note,
    Footnote,
    BibliographyItem,
    AppendixLabel,
    AppendixTitle,
    TitlePage,
    Heading5, Heading6, Heading7, Heading8, Heading9
}
