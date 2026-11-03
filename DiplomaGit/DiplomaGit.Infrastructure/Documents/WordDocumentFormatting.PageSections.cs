using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    internal static readonly XNamespace PageSections = "urn:diplomagit:page-sections:v1";

    private static void WritePageSetupMetadata(XDocument document, DocumentContent content)
    {
        if (!content.Blocks.Any(block => block.PageSetup is not null)) return;
        var root = document.Root!;
        root.SetAttributeValue(XNamespace.Xmlns + "dgPage", PageSections.NamespaceName);
        XNamespace compatibility = "http://schemas.openxmlformats.org/markup-compatibility/2006";
        var ignored = ((string?)root.Attribute(compatibility + "Ignorable") ?? "")
            .Split(' ', StringSplitOptions.RemoveEmptyEntries).Append("dgPage").Distinct();
        root.SetAttributeValue(compatibility + "Ignorable", string.Join(" ", ignored));
        var elements = root.Element(W + "body")!.Elements()
            .Where(element => element.Name != W + "sectPr" && ReadStyleId(element) != "DiplomaGitTableTail").ToArray();
        foreach (var pair in content.Blocks.Select((block, index) => (block, index)))
        {
            if (pair.block.PageSetup is not { } setup) continue;
            elements[pair.index].SetAttributeValue(PageSections + "size", setup.Size);
            elements[pair.index].SetAttributeValue(PageSections + "orientation", setup.Orientation);
        }
    }

    private static DocumentPageSetup? ReadPageSetup(XElement element)
    {
        if (element.Attribute(PageSections + "size") is null) return null;
        if (!Enum.TryParse<PageSize>((string?)element.Attribute(PageSections + "size"), out var size)
            || !Enum.IsDefined(size)
            || !Enum.TryParse<PageOrientation>((string?)element.Attribute(PageSections + "orientation"), out var orientation)
            || !Enum.IsDefined(orientation))
            throw new InvalidDataException("Некорректные параметры секции DOCX.");
        return new DocumentPageSetup { Size = size, Orientation = orientation };
    }

    private static void ApplyPageSections(XDocument document, DocumentStyleDefinition style)
    {
        var body = document.Root!.Element(W + "body")!;
        var elements = body.Elements().ToArray();
        var currentStyle = style;
        var hasContent = false;
        var splitCurrentSection = false;
        foreach (var element in elements)
        {
            var setup = ReadPageSetup(element);
            if (setup is not null)
            {
                if (hasContent)
                {
                    var template = element.ElementsAfterSelf().Prepend(element)
                        .SelectMany(item => item.DescendantsAndSelf(W + "sectPr")).First();
                    var closing = new XElement(template);
                    if (splitCurrentSection) closing.Element(W + "pgNumType")?.Attribute(W + "start")?.Remove();
                    SetSectionPaper(closing, currentStyle.Layout.Page);
                    var boundary = new XElement(W + "p", new XAttribute(PageSections + "boundary", "1"),
                        new XElement(W + "pPr",
                            new XElement(W + "spacing", new XAttribute(W + "before", 0), new XAttribute(W + "after", 0),
                                new XAttribute(W + "line", 1), new XAttribute(W + "lineRule", "exact")),
                            closing));
                    element.AddBeforeSelf(boundary);
                    splitCurrentSection = true;
                }
                currentStyle = DocumentSectionStyle.Apply(currentStyle, setup);
                element.Element(W + "pPr")?.Element(W + "pageBreakBefore")?.Remove();
            }

            foreach (var section in element.DescendantsAndSelf(W + "sectPr"))
            {
                SetSectionPaper(section, currentStyle.Layout.Page);
                if (splitCurrentSection) section.Element(W + "pgNumType")?.Attribute(W + "start")?.Remove();
                splitCurrentSection = false;
            }
            if (element.Name != W + "sectPr") hasContent = true;
        }
    }

    private static void SetSectionPaper(XElement section, PageLayoutDefinition page)
    {
        var landscape = page.Orientation == PageOrientation.Landscape;
        var width = page.WidthMm ?? (landscape ? (page.Size == PageSize.A3 ? 420 : 297) : (page.Size == PageSize.A3 ? 297 : 210));
        var height = page.HeightMm ?? (landscape ? (page.Size == PageSize.A3 ? 297 : 210) : (page.Size == PageSize.A3 ? 420 : 297));
        var size = section.Element(W + "pgSz")!;
        size.SetAttributeValue(W + "w", MillimetersToTwips(width));
        size.SetAttributeValue(W + "h", MillimetersToTwips(height));
        size.SetAttributeValue(W + "orient", landscape ? "landscape" : "portrait");
        size.Attribute(W + "code")?.Remove();
        Set(section, "type", "nextPage");
    }
}
