using System.IO.Compression;
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    internal static DocumentContent Read(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

        var document = ReadXmlPart(archive, "word/document.xml");
        RestoreTableContinuations(document);
        var relationships = ReadDocumentRelationships(archive);
        var hyperlinkTargets = ReadHyperlinkTargets(relationships);
        var body = document.Root?.Element(W + "body")
            ?? throw new InvalidDataException("DOCX body отсутствует.");
        var numbering = ReadOptionalXmlPart(archive, "word/numbering.xml");
        foreach (var continuation in body.Elements().Where(item => item.Attribute(Pagination + "continuation") is not null).ToArray())
        {
            if (continuation.PreviousNode is XElement previous)
            {
                previous.Element(W + "pPr")?.Element(W + "sectPr")?.Remove();
                previous.Add(continuation.Elements().Where(item => item.Name != W + "pPr").ToArray());
                continuation.Remove();
            }
        }
        body.Elements().Where(item => item.Attribute(Pagination + "sectionBoundary") is not null).Remove();

        var blocks = ReadBodyBlocks(archive, body, relationships, hyperlinkTargets, numbering);
        return new DocumentContent { Blocks = blocks };
    }

    private static XDocument ReadDocumentRelationships(ZipArchive archive)
    {
        return ReadOptionalXmlPart(archive, "word/_rels/document.xml.rels")
            ?? new XDocument(new XElement(Rel + "Relationships"));
    }

    private static Dictionary<string, string> ReadHyperlinkTargets(XDocument relationships)
    {
        return relationships.Root!
            .Elements(Rel + "Relationship")
            .Where(IsHyperlinkRelationship)
            .ToDictionary(
                relationship => (string)relationship.Attribute("Id")!,
                relationship => (string)relationship.Attribute("Target")!);
    }

    private static bool IsHyperlinkRelationship(XElement relationship)
    {
        var type = (string?)relationship.Attribute("Type");
        return type?.EndsWith("/hyperlink", StringComparison.Ordinal) == true;
    }

    private static List<DocumentBlock> ReadBodyBlocks(
        ZipArchive archive,
        XElement body,
        XDocument relationships,
        IReadOnlyDictionary<string, string> hyperlinkTargets,
        XDocument? numbering)
    {
        var blocks = new List<DocumentBlock>();
        var seenLists = new HashSet<string>();

        foreach (var element in body.Elements())
        {
            if (element.Attribute(PageSections + "boundary") is not null) continue;
            var objectBlock = ReadObject(archive, element, relationships);
            if (objectBlock is not null)
            {
                blocks.Add(objectBlock with { PageSetup = ReadPageSetup(element), Alignment = ReadManualAlignment(element) });
                continue;
            }

            if (element.Name != W + "p" || ReadStyleId(element) == "DiplomaGitTableTail")
                continue;

            blocks.Add(ReadTextBlock(element, hyperlinkTargets, numbering, seenLists) with { PageSetup = ReadPageSetup(element), Alignment = ReadManualAlignment(element) });
        }

        return blocks;
    }

    private static DocumentBlock ReadTextBlock(
        XElement paragraph,
        IReadOnlyDictionary<string, string> hyperlinkTargets,
        XDocument? numbering,
        HashSet<string> seenLists)
    {
        var styleId = ReadStyleId(paragraph);
        var blockType = ReadBlockType(styleId);
        var runs = ReadTextRuns(paragraph, blockType, styleId, hyperlinkTargets);
        var listProperties = paragraph.Element(W + "pPr")?.Element(W + "numPr");
        var listId = (string?)listProperties?.Element(W + "numId")?.Attribute(W + "val");
        var listLevel = (int?)listProperties?.Element(W + "ilvl")?.Attribute(W + "val");

        if (!IsListBlock(blockType))
        {
            listId = null;
            listLevel = null;
        }

        return new DocumentBlock
        {
            Alignment = ReadManualAlignment(paragraph),
            Checked = (bool?)paragraph.Attribute(BlockIdentity + "checked"),
            BlockId = ReadBlockId(paragraph),
            Type = blockType,
            Text = string.Concat(runs.Select(run => run.Text)),
            Runs = runs.Any(run => run.Link is not null || run.Bold.HasValue) ? runs : null,
            ListIncludeParentNumbers = (bool?)paragraph.Attribute(BlockIdentity + "listParents"),
            ListId = listId,
            ListLevel = listLevel + 1,
            ListStartAt = ReadListStart(numbering, listId, listLevel, seenLists),
            Bookmark = ReadBookmark(paragraph)
        };
    }

    private static string? ReadStyleId(XElement paragraph)
    {
        return (string?)paragraph.Element(W + "pPr")?.Element(W + "pStyle")?.Attribute(W + "val");
    }

    private static DocumentBlockType ReadBlockType(string? styleId)
    {
        if (styleId == "DiplomaGitTocTitle")
            return DocumentBlockType.StructuralHeading;

        if (styleId?.StartsWith(StylePrefix, StringComparison.Ordinal) == true
            && Enum.TryParse<DocumentBlockType>(styleId[StylePrefix.Length..], out var semanticType)
            && Enum.IsDefined(semanticType))
        {
            return semanticType;
        }

        return styleId switch
        {
            "Heading1" => DocumentBlockType.Heading1,
            "Heading2" => DocumentBlockType.Heading2,
            "Heading3" => DocumentBlockType.Heading3,
            "Heading4" => DocumentBlockType.Heading4,
            "Heading5" => DocumentBlockType.Heading5,
            "Heading6" => DocumentBlockType.Heading6,
            "Heading7" => DocumentBlockType.Heading7,
            "Heading8" => DocumentBlockType.Heading8,
            "Heading9" => DocumentBlockType.Heading9,
            _ => DocumentBlockType.Paragraph
        };
    }

    private static List<DocumentTextRun> ReadTextRuns(
        XElement paragraph,
        DocumentBlockType blockType,
        string? paragraphStyleId,
        IReadOnlyDictionary<string, string> hyperlinkTargets)
    {
        var runs = new List<DocumentTextRun>();

        foreach (var element in paragraph.Descendants(W + "r"))
        {
            var text = ReadText(element);
            if (text.Length == 0)
                continue;

            var link = ReadHyperlink(element, hyperlinkTargets);
            var properties = element.Element(W + "rPr");
            var runStyleId = (string?)properties?.Element(W + "rStyle")?.Attribute(W + "val");
            if (runStyleId == "DiplomaGitCheckbox") continue;
            if (runStyleId == HeadingNumberStyle && HeadingLevel(blockType) >= 0)
                continue;

            runs.Add(new DocumentTextRun
            {
                Text = text,
                Link = link,
                Bold = ReadManualBold(properties, runStyleId, paragraphStyleId)
            });
        }

        return runs;
    }

    private static string? ReadHyperlink(XElement run, IReadOnlyDictionary<string, string> targets)
    {
        var hyperlink = run.Ancestors(W + "hyperlink").FirstOrDefault();
        string? link = null;

        if (hyperlink?.Attribute(W + "anchor") is { } anchor)
            link = "#" + anchor.Value;
        else if (hyperlink?.Attribute(R + "id") is { } relationshipId)
            targets.TryGetValue(relationshipId.Value, out link);

        return link is not null && IsSafeHyperlink(link) ? link : null;
    }

    private static bool? ReadManualBold(XElement? properties, string? runStyleId, string? paragraphStyleId)
    {
        if (runStyleId == "DiplomaGitManualBold")
            return true;
        if (runStyleId == "DiplomaGitManualNotBold")
            return false;

        // Codec-owned properties describe the profile, not a manual override.
        var inheritsProfile = runStyleId == TextRunStyle
            || paragraphStyleId?.StartsWith(StylePrefix, StringComparison.Ordinal) == true;
        if (inheritsProfile || properties?.Element(W + "b") is not { } bold)
            return null;

        return (string?)bold.Attribute(W + "val") is not ("0" or "false" or "off");
    }

    private static bool IsListBlock(DocumentBlockType type) => type is
        DocumentBlockType.NumberedList or DocumentBlockType.UnorderedList
        or DocumentBlockType.LetteredList or DocumentBlockType.BibliographyItem;

    private static int? ReadListStart(XDocument? numbering, string? listId, int? level, HashSet<string> seenLists)
    {
        if (listId is null || !seenLists.Add(listId) || numbering is null)
            return null;

        var instance = numbering.Root!.Elements(W + "num")
            .Single(element => (string?)element.Attribute(W + "numId") == listId);
        var abstractId = (string?)instance.Element(W + "abstractNumId")?.Attribute(W + "val");
        var definition = numbering.Root.Elements(W + "abstractNum")
            .Single(element => (string?)element.Attribute(W + "abstractNumId") == abstractId);
        var listLevel = definition.Elements(W + "lvl")
            .Single(element => (int?)element.Attribute(W + "ilvl") == (level ?? 0));
        var start = (int?)listLevel.Element(W + "start")?.Attribute(W + "val");

        return start == 1 ? null : start;
    }

    private static string? ReadBookmark(XElement paragraph)
    {
        return paragraph.Elements(W + "bookmarkStart")
            .Select(bookmark => (string?)bookmark.Attribute(W + "name"))
            .FirstOrDefault(name => name is not null
                && !name.StartsWith("_dg_toc_", StringComparison.Ordinal)
                && !name.StartsWith("_dgb_", StringComparison.Ordinal));
    }

    private static Guid? ReadBlockId(XElement element)
    {
        var value = (string?)element.DescendantsAndSelf().Attributes(BlockIdentity + "id").FirstOrDefault();
        return value is not null && Guid.TryParseExact(value, "N", out var id) ? id : null;
    }
}
