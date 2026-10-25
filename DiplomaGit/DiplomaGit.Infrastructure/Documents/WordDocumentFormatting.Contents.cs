using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    private static void WriteContentsObject(
        XElement paragraph,
        DocumentBlock[] blocks,
        XElement[] paragraphs,
        DocumentStyleDefinition style,
        XDocument definitions)
    {
        var entries = new List<XElement>();
        var rules = style.Rules.TableOfContents;
        EnsureContentsStyles(style, definitions);

        for (var index = 0; index < blocks.Length; index++)
        {
            var block = blocks[index];
            if (IsContentsTitle(block))
                continue;

            var level = GetContentsLevel(block, rules);
            if (level < rules.MinimumHeadingLevel || level > rules.MaximumHeadingLevel)
                continue;

            var bookmark = "_dg_toc_" + index;
            AddContentsBookmark(paragraphs[index], bookmark, index);
            entries.Add(CreateContentsEntry(paragraphs[index], bookmark, level, style, rules));
        }

        AddContentsField(entries, style, rules);

        var tag = new XElement(W + "sdtPr",
            new XElement(W + "tag", new XAttribute(W + "val", "DiplomaGitToc")));
        var content = new XElement(W + "sdtContent", entries);
        paragraph.ReplaceWith(new XElement(W + "sdt", tag, content));
    }

    private static int GetContentsLevel(DocumentBlock block, TableOfContentsRulesDefinition rules)
    {
        if (block.Type == DocumentBlockType.StructuralHeading && rules.IncludeStructuralHeadings)
            return 1;

        return HeadingLevel(block.Type) + 1;
    }

    private static ParagraphStyleDefinition GetContentsEntryStyle(DocumentStyleDefinition style, int level)
    {
        var kind = (SemanticBlockKind)((int)SemanticBlockKind.TocEntry1 + Math.Min(level - 1, 3));
        return style.BlockStyles.Get(kind).Paragraph;
    }

    private static void AddContentsBookmark(XElement heading, string name, int index)
    {
        var id = 100000 + index;
        heading.Add(
            new XElement(W + "bookmarkStart",
                new XAttribute(W + "id", id),
                new XAttribute(W + "name", name)),
            new XElement(W + "bookmarkEnd", new XAttribute(W + "id", id)));
    }

    private static XElement CreateContentsEntry(
        XElement heading,
        string bookmark,
        int level,
        DocumentStyleDefinition style,
        TableOfContentsRulesDefinition rules)
    {
        var entry = StyledParagraph(ReadParagraphText(heading), GetContentsEntryStyle(style, level));
        var properties = entry.Element(W + "pPr")!;
        Set(properties, "pStyle", "TOC" + level);

        var runs = entry.Elements(W + "r").ToArray();
        runs.Remove();
        entry.Add(new XElement(W + "hyperlink", new XAttribute(W + "anchor", bookmark), runs));

        if (rules.IncludePageNumbers)
            AddContentsPageReference(entry, properties, bookmark, rules.UseDotLeader);

        return entry;
    }

    private static void AddContentsPageReference(
        XElement entry,
        XElement properties,
        string bookmark,
        bool useDotLeader)
    {
        properties.Element(W + "tabs")?.Remove();
        var pageNumberTab = new XElement(W + "tab",
            new XAttribute(W + "val", "right"),
            new XAttribute(W + "pos", 8500),
            new XAttribute(W + "leader", useDotLeader ? "dot" : "none"));
        properties.Add(new XElement(W + "tabs", pageNumberTab));

        entry.Add(
            new XElement(W + "r", new XElement(W + "tab")),
            new XElement(W + "fldSimple",
                new XAttribute(W + "instr", $" PAGEREF {bookmark} \\h "),
                new XElement(W + "r", new XElement(W + "t", ""))));
    }

    private static void EnsureContentsStyles(DocumentStyleDefinition style, XDocument definitions)
    {
        for (var level = 1; level <= 9; level++)
        {
            var entryStyle = GetContentsEntryStyle(style, level);
            var paragraphProperties = new XElement(W + "pPr");
            var runProperties = new XElement(W + "rPr");
            ApplyParagraph(paragraphProperties, entryStyle);
            ApplyRun(runProperties, entryStyle);

            var styleId = "TOC" + level;
            definitions.Root!.Elements(W + "style")
                .Where(element => (string?)element.Attribute(W + "styleId") == styleId)
                .Remove();

            definitions.Root.Add(new XElement(W + "style",
                new XAttribute(W + "type", "paragraph"),
                new XAttribute(W + "styleId", styleId),
                new XElement(W + "name", new XAttribute(W + "val", "toc " + level)),
                new XElement(W + "basedOn", new XAttribute(W + "val", "Normal")),
                paragraphProperties,
                runProperties));
        }
    }

    private static void AddContentsField(
        List<XElement> entries,
        DocumentStyleDefinition style,
        TableOfContentsRulesDefinition rules)
    {
        // Keep delimiters inside entries: marker-only paragraphs take up space in Google Docs.
        if (entries.Count == 0)
            entries.Add(StyledParagraph("", GetContentsEntryStyle(style, 1)));

        var start = new[]
        {
            CreateFieldMarker("begin"),
            CreateFieldInstruction(CreateContentsInstruction(rules)),
            CreateFieldMarker("separate")
        };
        entries[0].Element(W + "pPr")!.AddAfterSelf(start);
        entries[^1].Add(CreateFieldMarker("end"));

        foreach (var entry in entries)
            ApplyContentsFieldFormatting(entry);
    }

    private static string CreateContentsInstruction(TableOfContentsRulesDefinition rules)
    {
        var instruction = $" TOC \\o \"{rules.MinimumHeadingLevel}-{rules.MaximumHeadingLevel}\" \\h \\z ";
        if (rules.IncludeStructuralHeadings)
            instruction += " \\t \"DiplomaGitStructuralHeading,1\" ";
        if (!rules.IncludePageNumbers)
            instruction += " \\n \"1-9\" ";

        return instruction;
    }

    private static void ApplyContentsFieldFormatting(XElement entry)
    {
        // Invisible runs must use the entry's font rather than the potentially larger body font.
        var entryFormat = entry.Descendants(W + "rPr").First();
        var unformattedRuns = entry.Descendants(W + "r").Where(run => run.Element(W + "rPr") is null);
        foreach (var run in unformattedRuns)
            run.AddFirst(new XElement(entryFormat));
    }
}
