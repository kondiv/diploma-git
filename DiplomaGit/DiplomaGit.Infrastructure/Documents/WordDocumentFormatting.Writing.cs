using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    private static int WriteParagraphs(
        XElement[] paragraphs,
        DocumentBlock[] content,
        DocumentStyleDefinition style,
        XDocument definitions,
        XDocument relationships,
        XDocument numbering)
    {
        var listIds = new Dictionary<string, int>();
        var previousList = string.Empty;
        var groupIndex = 0;
        var nextNumberingId = 0;
        var headingCounters = new int[9];

        for (var index = 0; index < content.Length; index++)
        {
            var block = content[index];
            var paragraph = paragraphs[index];
            var blockStyle = GetBlockStyle(style, block.Type);
            var properties = paragraph.Element(W + "pPr") ?? new XElement(W + "pPr");
            if (properties.Parent is null) paragraph.AddFirst(properties);
            var headingLevel = HeadingLevel(block.Type);
            var styleId = EnsureParagraphStyle(definitions, properties, block, headingLevel);

            ApplyParagraph(properties, blockStyle.Paragraph);
            if (headingLevel >= 0 || block.Type == DocumentBlockType.StructuralHeading)
            {
                properties.Element(W + "numPr")?.Remove();
                Set(properties, "outlineLvl", IsContentsTitle(block) ? 9 : Math.Max(headingLevel, 0));
            }
            var baseRun = paragraph.Descendants(W + "rPr").FirstOrDefault();
            WriteParagraphRuns(paragraph, block, blockStyle.Paragraph, style.InlineStyles, relationships, baseRun, index);

            ApplyChecklist(paragraph, block);
            UpdateParagraphStyle(definitions, properties, styleId, headingLevel, baseRun, blockStyle.Paragraph);
            if (block.Bookmark is not null)
                paragraph.Add(new XElement(W + "bookmarkEnd", new XAttribute(W + "id", index)));

            if (blockStyle.List is { } list)
            {
                if (block.ListIncludeParentNumbers is { } includeParents)
                    list = list with { IncludeParentNumbers = includeParents,
                        LevelIndentStepMm = includeParents ? Math.Min(list.LevelIndentStepMm, 6.25m) : list.LevelIndentStepMm };
                if (block.ListLevel is < 1 or > 9 || block.ListStartAt is < 1 or > 999999)
                    throw new ArgumentOutOfRangeException(nameof(content), "Уровень списка 1–9, начало нумерации 1–999999.");
                var key = block.ListId is null
                    ? (previousList == block.Type.ToString() ? previousList + groupIndex : block.Type.ToString() + ++groupIndex)
                    : block.Type + ":" + block.ListId;
                if (!listIds.TryGetValue(key, out var id) || block.ListStartAt.HasValue)
                {
                    id = ++nextNumberingId;
                    listIds[key] = id;
                    AddNumbering(numbering.Root!, id, list, block.ListStartAt ?? 1, blockStyle.Paragraph);
                }
                WriteListProperties(properties, list, block.ListLevel ?? list.Level, id, blockStyle.Paragraph.RightIndentMm);
                previousList = block.Type.ToString();
            }
            else previousList = string.Empty;

            WriteHeadingNumber(block, properties, blockStyle.Paragraph, style.Rules.HeadingNumbering, headingCounters);
            // List and heading properties must not restore indents after manual alignment.
            ApplyManualAlignment(paragraph, block);
        }

        return nextNumberingId;
    }
}

