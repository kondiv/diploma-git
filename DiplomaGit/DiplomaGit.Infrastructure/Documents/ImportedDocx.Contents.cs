// Читает оглавление исходного DOCX с текстом, ссылками и номерами страниц.
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class ImportedDocx
{
    private static bool IsContentsObject(XElement element) =>
        element.Name == W + "sdt" && (
            element.Descendants(W + "docPartGallery").Any(gallery =>
                (string?)gallery.Attribute(W + "val") == "Table of Contents")
            || element.Descendants(W + "instrText").Any(instruction =>
                instruction.Value.TrimStart().StartsWith("TOC ", StringComparison.Ordinal)));

    private static DocumentBlock ReadContents(
        XElement element, ImportedDocxStyles resolver, XDocument? relationships, XDocument? numbering)
    {
        var paragraphs = element.Name == W + "p"
            ? new[] { element }
            : element.Element(W + "sdtContent")?.Elements(W + "p") ?? [];
        var entries = paragraphs
            .Select(paragraph => ReadContentsEntry(paragraph, resolver, relationships, numbering)).ToArray();
        return new DocumentBlock
        {
            Type = DocumentBlockType.TableOfContents,
            Text = string.Concat(element.Descendants(W + "t").Select(text => text.Value)),
            IsReadOnly = true,
            ImportedContents = entries
        };
    }

    private static ImportedContentsEntry ReadContentsEntry(
        XElement paragraph, ImportedDocxStyles resolver, XDocument? relationships, XDocument? numbering)
    {
        var block = ReadParagraph(paragraph, resolver, relationships, numbering);
        var separator = block.Text.LastIndexOf('\t');
        var labelLength = separator < 0 ? block.Text.Length : separator;
        var remaining = labelLength;
        var labelRuns = new List<DocumentTextRun>();
        foreach (var run in block.Runs ?? [])
        {
            var length = Math.Min(remaining, run.Text.Length);
            if (length > 0)
                labelRuns.Add(run with
                {
                    Text = run.Text[..length]
                });
            remaining -= length;
        }
        var tab = paragraph.Element(W + "pPr")?.Element(W + "tabs")?.Elements(W + "tab")
            .LastOrDefault(stop => (string?)stop.Attribute(W + "val") == "right");
        return new ImportedContentsEntry
        {
            Text = block.Text[..labelLength],
            PageNumber = separator < 0 ? null : block.Text[(separator + 1)..],
            Formatting = block.Formatting!,
            Runs = labelRuns,
            TabPositionMm = tab is null ? null : ImportedDocxStyles.TwipsToMm(ImportedDocxStyles.Number(tab, "pos")),
            DottedLeader = (string?)tab?.Attribute(W + "leader") == "dot"
        };
    }
}
