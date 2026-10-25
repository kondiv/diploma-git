using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    private static void EnsureTextStyles(XDocument definitions)
    {
        foreach (var id in new[] { TextRunStyle, HeadingNumberStyle })
            if (!definitions.Root!.Elements(W + "style").Any(item => (string?)item.Attribute(W + "styleId") == id))
                definitions.Root.Add(new XElement(W + "style", new XAttribute(W + "type", "character"),
                new XAttribute(W + "styleId", id), new XElement(W + "name", new XAttribute(W + "val", id))));
        foreach (var bold in new[] { true, false })
        {
            var id = bold ? "DiplomaGitManualBold" : "DiplomaGitManualNotBold";
            if (!definitions.Root!.Elements(W + "style").Any(item => (string?)item.Attribute(W + "styleId") == id))
                definitions.Root.Add(new XElement(W + "style", new XAttribute(W + "type", "character"),
                new XAttribute(W + "styleId", id), new XElement(W + "name", new XAttribute(W + "val", id)),
                new XElement(W + "rPr", new XElement(W + "b", new XAttribute(W + "val", bold ? "1" : "0")),
                    new XElement(W + "bCs", new XAttribute(W + "val", bold ? "1" : "0")))));
        }
    }

    private static void UpdateParagraphStyle(
        XDocument definitions,
        XElement properties,
        string styleId,
        int headingLevel,
        XElement? baseRun,
        ParagraphStyleDefinition paragraphStyle)
    {
        var nativeStyle = definitions.Root!.Elements(W + "style")
            .Single(item => (string?)item.Attribute(W + "styleId") == styleId);
        if (headingLevel >= 0)
        {
            nativeStyle.SetAttributeValue(W + "customStyle", null);
            var name = nativeStyle.Element(W + "name");
            if (name is null)
                nativeStyle.AddFirst(new XElement(W + "name", new XAttribute(W + "val", "heading " + (headingLevel + 1))));
            else
                name.SetAttributeValue(W + "val", "heading " + (headingLevel + 1));
        }
        if (nativeStyle.Element(W + "pPr") is null || headingLevel >= 0)
        {
            nativeStyle.Element(W + "pPr")?.Remove();
            nativeStyle.Element(W + "rPr")?.Remove();
            var styleProperties = new XElement(properties);
            styleProperties.Element(W + "pStyle")?.Remove();
            var styleRun = baseRun is null ? new XElement(W + "rPr") : new XElement(baseRun);
            ApplyRun(styleRun, paragraphStyle);
            nativeStyle.Add(styleProperties, styleRun);
        }
    }

    private static string EnsureParagraphStyle(XDocument definitions, XElement properties, DocumentBlock block, int headingLevel)
    {
        var styleId = IsContentsTitle(block) ? "DiplomaGitTocTitle" : headingLevel >= 0 ? block.Type.ToString() : StylePrefix + block.Type;
        Set(properties, "pStyle", styleId);
        if (!definitions.Root!.Elements(W + "style").Any(item => (string?)item.Attribute(W + "styleId") == styleId))
        {
            definitions.Root.Add(new XElement(W + "style", new XAttribute(W + "type", "paragraph"),
        new XAttribute(W + "styleId", styleId),
        new XElement(W + "name", new XAttribute(W + "val", block.Type.ToString())),
        new XElement(W + "basedOn", new XAttribute(W + "val", headingLevel >= 0 ? "Normal" : HeadingBase(block.Type))),
        new XElement(W + "qFormat")));
        }
        return styleId;
    }
}
