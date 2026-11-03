// Отделяет ненумерованные страницы разделом DOCX вместо несовместимых с Google Docs вложенных полей.
using System.IO.Compression;
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    private static void ApplyNumberedSection(ZipArchive zip, XDocument document,
        XDocument relationships, DocumentLayout layout, PageNumberingDefinition settings)
    {
        if (!settings.Enabled || settings.FirstNumberedPage <= 1) return;
        var target = settings.FirstNumberedPage - 1;
        var body = document.Root!.Element(W + "body")!;
        var elements = body.Elements().Where(element => element.Name != W + "sectPr"
            && ReadStyleId(element) != "DiplomaGitTableTail").ToArray();
        XElement? boundary = null;
        foreach (var plan in layout.Blocks)
        {
            if (plan.PageIndex >= target)
            {
                boundary = elements[plan.BlockIndex];
                break;
            }
            if (plan.Lines.Any(line => line.PageIndex >= target))
            {
                var paragraph = elements[plan.BlockIndex];
                var marker = paragraph.Descendants(W + "br")
                    .Where(item => item.Attribute(Pagination + "generated") is not null)
                    .ElementAt(target - plan.PageIndex - 1);
                boundary = SplitNumberedParagraph(paragraph, marker);
                break;
            }
            if (plan.Rows.Any(row => row.EndPageIndex >= target)) return;
        }
        // Для границы внутри сложного объекта сохраняем прежнее поле до поддержки такого разбиения.
        if (boundary is null && layout.PageCount > target) return;

        var finalSection = body.Element(W + "sectPr")!;
        var initialSection = new XElement(finalSection);
        var inHeader = settings.Position is PageNumberPosition.TopLeft
            or PageNumberPosition.TopCenter or PageNumberPosition.TopRight;
        var referenceName = W + (inHeader ? "headerReference" : "footerReference");
        foreach (var reference in initialSection.Elements(referenceName).ToArray())
        {
            var sourceId = (string?)reference.Attribute(R + "id");
            var source = relationships.Root!.Elements().Single(item => (string?)item.Attribute("Id") == sourceId);
            var sourcePath = ((string)source.Attribute("Target")!).TrimStart('/');
            if (!sourcePath.StartsWith("word/", StringComparison.Ordinal)) sourcePath = "word/" + sourcePath;
            var part = ReadXmlPart(zip, sourcePath);
            part.Descendants(W + "p").Where(ContainsPageNumberField).Remove();
            var variant = (string?)reference.Attribute(W + "type") ?? "default";
            var relationshipId = RegisterUnnumberedPart(zip, relationships, part, inHeader, variant);
            reference.SetAttributeValue(R + "id", relationshipId);
        }

        if (boundary is null)
        {
            finalSection.ReplaceWith(initialSection);
            return;
        }
        var previous = boundary.PreviousNode as XElement;
        if (previous?.Name != W + "p")
        {
            previous = new XElement(W + "p", new XAttribute(Pagination + "sectionBoundary", "1"));
            boundary.AddBeforeSelf(previous);
        }
        EnsureParagraphProperties(previous).Add(initialSection);
        finalSection.Element(W + "titlePg")?.Remove();
        finalSection.Add(new XElement(W + "titlePg", new XAttribute(W + "val", "0")));
        var defaultReference = finalSection.Elements(referenceName)
            .FirstOrDefault(item => (string?)item.Attribute(W + "type") == "default");
        var firstReference = finalSection.Elements(referenceName)
            .FirstOrDefault(item => (string?)item.Attribute(W + "type") == "first");
        if (defaultReference is not null && firstReference is not null)
            firstReference.SetAttributeValue(R + "id", (string?)defaultReference.Attribute(R + "id"));
        var numbering = finalSection.Element(W + "pgNumType");
        numbering?.SetAttributeValue(W + "start", settings.StartAt);
        boundary.Element(W + "pPr")?.Element(W + "pageBreakBefore")?.Remove();
        NormalizeNumberFields(zip, settings);
    }

    private static string RegisterUnnumberedPart(ZipArchive zip, XDocument relationships,
        XDocument part, bool inHeader, string variant)
    {
        var emptyPath = (inHeader ? "header" : "footer") + "Unnumbered" + variant + ".xml";
        WriteXmlPart(zip, "word/" + emptyPath, part);
        var relationshipId = "dgUnnumbered";
        while (relationships.Root!.Elements().Any(item => (string?)item.Attribute("Id") == relationshipId))
            relationshipId += "x";
        relationships.Root!.Add(new XElement(Rel + "Relationship",
            new XAttribute("Id", relationshipId),
            new XAttribute("Type", R.NamespaceName + (inHeader ? "/header" : "/footer")),
            new XAttribute("Target", emptyPath)));
        EnsurePart(zip, relationships, inHeader ? "header" : "footer", emptyPath,
            $"application/vnd.openxmlformats-officedocument.wordprocessingml.{(inHeader ? "header" : "footer")}+xml");
        return relationshipId;
    }

    private static void NormalizeNumberFields(ZipArchive zip, PageNumberingDefinition settings)
    {
        foreach (var entry in zip.Entries.Where(entry => entry.FullName.StartsWith("word/", StringComparison.Ordinal)
            && (entry.FullName.Contains("footer", StringComparison.Ordinal) || entry.FullName.Contains("header", StringComparison.Ordinal))
            && entry.FullName.EndsWith(".xml", StringComparison.Ordinal)).Select(entry => entry.FullName).ToArray())
        {
            var part = ReadXmlPart(zip, entry);
            foreach (var paragraph in part.Descendants(W + "p").Where(ContainsPageNumberField))
            {
                var formatting = paragraph.Descendants(W + "rPr").FirstOrDefault();
                var savedFormatting = formatting is null ? null : new XElement(formatting);
                paragraph.Elements().Where(item => item.Name != W + "pPr").Remove();
                paragraph.Add(new XElement(W + "r", TextNodes(settings.Prefix)),
                    new XElement(W + "fldSimple", new XAttribute(W + "instr", " PAGE "),
                        new XElement(W + "r", TextNodes(settings.StartAt.ToString(System.Globalization.CultureInfo.InvariantCulture)))),
                    new XElement(W + "r", TextNodes(settings.Suffix)));
                if (savedFormatting is not null)
                {
                    foreach (var run in paragraph.Descendants(W + "r"))
                        run.AddFirst(new XElement(savedFormatting));
                }
            }
            WriteXmlPart(zip, entry, part);
        }
    }

    private static XElement SplitNumberedParagraph(XElement paragraph, XElement marker)
    {
        var continuation = new XElement(paragraph.Name, paragraph.Attributes(),
            new XAttribute(Pagination + "continuation", "1"));
        continuation.Attributes().Where(attribute => attribute.Name.Namespace == PageSections).Remove();
        if (paragraph.Element(W + "pPr") is { } properties) continuation.Add(new XElement(properties));
        XElement cursor = marker;
        XElement? tail = null;
        while (cursor.Parent is { } parent && parent != paragraph)
        {
            var wrapper = new XElement(parent.Name, parent.Attributes());
            if (parent.Element(W + "rPr") is { } runProperties) wrapper.Add(new XElement(runProperties));
            if (tail is not null) wrapper.Add(tail);
            var following = cursor.ElementsAfterSelf().ToArray();
            following.Remove();
            wrapper.Add(following);
            tail = wrapper;
            cursor = parent;
        }
        if (tail is not null) continuation.Add(tail);
        var remaining = cursor.ElementsAfterSelf().ToArray();
        remaining.Remove();
        continuation.Add(remaining);
        marker.Remove();
        paragraph.AddAfterSelf(continuation);
        return continuation;
    }
}
