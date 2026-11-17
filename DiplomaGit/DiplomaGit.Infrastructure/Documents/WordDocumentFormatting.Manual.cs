using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    private static void EnsureManualNamespace(XElement element)
    {
        var root = element.Document?.Root;
        if (root is null) return;
        root.SetAttributeValue(XNamespace.Xmlns + "dgBlock", BlockIdentity.NamespaceName);
        XNamespace compatibility = "http://schemas.openxmlformats.org/markup-compatibility/2006";
        var ignored = ((string?)root.Attribute(compatibility + "Ignorable") ?? "")
            .Split(' ', StringSplitOptions.RemoveEmptyEntries).Append("dgBlock").Distinct();
        root.SetAttributeValue(compatibility + "Ignorable", string.Join(" ", ignored));
    }

    internal static void ApplyChecklist(XElement paragraph, DocumentBlock block)
    {
        paragraph.Elements(W + "r").Where(run =>
            (string?)run.Element(W + "rPr")?.Element(W + "rStyle")?.Attribute(W + "val") == "DiplomaGitCheckbox").Remove();
        EnsureManualNamespace(paragraph);
        paragraph.SetAttributeValue(BlockIdentity + "checked", block.Checked);
        if (block.Checked is not { } isChecked) return;
        var properties = paragraph.Element(W + "pPr");
        var marker = new XElement(W + "r",
            new XElement(W + "rPr", new XElement(W + "rStyle", new XAttribute(W + "val", "DiplomaGitCheckbox"))),
            new XElement(W + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), isChecked ? "☑ " : "☐ "));
        if (properties is null) paragraph.AddFirst(marker);
        else properties.AddAfterSelf(marker);
    }

    internal static TextAlignment? ReadManualAlignment(XElement element)
    {
        if (Enum.TryParse<TextAlignment>((string?)element.Attribute(BlockIdentity + "alignment"), out var alignment))
            return alignment;
        var nested = element.Element(W + "sdtContent")?.Elements()
            .FirstOrDefault(child => child.Name == W + "tbl" || child.Descendants(W + "drawing").Any());
        return nested is null ? null : ReadManualAlignment(nested);
    }

    internal static void ApplyManualAlignment(XElement element, DocumentBlock block)
    {
        if (block.Alignment is not { } alignment) return;
        EnsureManualNamespace(element);
        element.SetAttributeValue(BlockIdentity + "alignment", alignment.ToString());
        var name = element.Name == W + "tbl" ? "tblPr" : "pPr";
        var properties = element.Element(W + name);
        if (properties is null)
        {
            properties = new XElement(W + name);
            element.AddFirst(properties);
        }
        Set(properties, "jc", alignment == TextAlignment.Justify ? "both" : alignment.ToString().ToLowerInvariant());
        if (name == "pPr")
        {
            var indentation = properties.Element(W + "ind");
            if (indentation is null)
            {
                indentation = new XElement(W + "ind");
                properties.Add(indentation);
            }
            indentation.Attribute(W + "hanging")?.Remove();
            indentation.Attribute(W + "hangingChars")?.Remove();
            indentation.Attribute(W + "firstLineChars")?.Remove();
            indentation.SetAttributeValue(W + "firstLine", 0);
            indentation.Attribute(W + "leftChars")?.Remove();
            indentation.Attribute(W + "rightChars")?.Remove();
            indentation.SetAttributeValue(W + "left", 0);
            indentation.SetAttributeValue(W + "right", 0);
            // Logical indents take precedence over left/right in modern Word documents.
            indentation.SetAttributeValue(W + "start", 0);
            indentation.SetAttributeValue(W + "end", 0);
        }
    }
}
