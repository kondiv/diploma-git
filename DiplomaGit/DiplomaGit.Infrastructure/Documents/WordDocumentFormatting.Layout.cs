// Записывает параметры страниц, секций и колонтитулов в XML документа Word.
using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    private static void ApplyLayout(ZipArchive zip, XDocument document, DocumentLayoutDefinition layout,
        decimal defaultTabStopMm)
    {
        foreach (var section in document.Descendants(W + "sectPr"))
        {
            if (layout.Page.WidthMm is { } width && layout.Page.HeightMm is { } height)
            {
                var size = section.Element(W + "pgSz")!;
                size.SetAttributeValue(W + "w", MillimetersToTwips(width));
                size.SetAttributeValue(W + "h", MillimetersToTwips(height));
            }
            Set(section, "vAlign", layout.Page.VerticalAlignment == PageVerticalAlignment.Justify ? "both" : ToCamelCase(layout.Page.VerticalAlignment));
            section.Element(W + "cols")?.SetAttributeValue(W + "equalWidth", layout.Page.Columns.EqualWidth ? "1" : "0");
        }

        var settings = ReadXmlPart(zip, "word/settings.xml");
        Set(settings.Root!, "defaultTabStop", MillimetersToTwips(defaultTabStopMm));
        Toggle(settings.Root!, "autoHyphenation", layout.AutoHyphenation);
        Toggle(settings.Root!, "updateFields", true);
        NormalizeOrder(settings);
        WriteXmlPart(zip, "word/settings.xml", settings);

        var relationships = ReadXmlPart(zip, "word/_rels/document.xml.rels");
        var variants = document.Descendants().Where(element => element.Name == W + "headerReference" || element.Name == W + "footerReference")
            .Select(element => new { Id = (string?)element.Attribute(R + "id"), Type = (string?)element.Attribute(W + "type") })
            .ToDictionary(item => item.Id!, item => item.Type);

        foreach (var path in zip.Entries.Select(entry => entry.FullName)
            .Where(path => System.Text.RegularExpressions.Regex.IsMatch(path, "^word/(header|footer)[0-9]+\\.xml$")).ToArray())
        {
            var part = ReadXmlPart(zip, path);
            var relationshipId = (string?)relationships.Root!.Elements().FirstOrDefault(item =>
                (string?)item.Attribute("Target") == path[5..] || (string?)item.Attribute("Target") == "/" + path)?.Attribute("Id");

            var variant = relationshipId is null ? null : variants.GetValueOrDefault(relationshipId);

            var isHeader = path.Contains("/header", StringComparison.Ordinal);
            var contentStyle = (isHeader, variant) switch
            {
                (true, "first") => layout.HeaderFooter.FirstPageHeader ?? HeaderFooterContentDefinition.Empty,
                (false, "first") => layout.HeaderFooter.FirstPageFooter ?? HeaderFooterContentDefinition.Empty,
                (true, "even") => layout.HeaderFooter.EvenPageHeader ?? layout.HeaderFooter.Header,
                (false, "even") => layout.HeaderFooter.EvenPageFooter ?? layout.HeaderFooter.Footer,
                _ => isHeader ? layout.HeaderFooter.Header : layout.HeaderFooter.Footer
            };

            var paragraphStyle = contentStyle.Paragraph;
            foreach (var paragraph in part.Descendants(W + "p"))
            {
                SetDelayedPageNumber(paragraph, layout.PageNumbering);
                var properties = paragraph.Element(W + "pPr") ?? new XElement(W + "pPr");
                if (properties.Parent is null)
                    paragraph.AddFirst(properties);

                var alignment = properties.Element(W + "jc") is { } jc ? new XElement(jc) : null;
                ApplyParagraph(properties, paragraphStyle);

                if (alignment is not null)
                {
                    properties.Element(W + "jc")?.Remove();
                    properties.Add(alignment);
                }
                foreach (var run in paragraph.Descendants(W + "r"))
                {
                    var runProperties = run.Element(W + "rPr") ?? new XElement(W + "rPr");
                    if (runProperties.Parent is null)
                        run.AddFirst(runProperties);
                    ApplyRun(runProperties, paragraphStyle);
                }
            }
            NormalizeOrder(part);
            WriteXmlPart(zip, path, part);
        }
    }
}
