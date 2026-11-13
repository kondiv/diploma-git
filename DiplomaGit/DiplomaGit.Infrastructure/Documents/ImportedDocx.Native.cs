// Распознаёт собственный экспорт и контейнеры таблиц и изображений с подписями.
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class ImportedDocx
{
    private static bool CanReadNativeDocument(ImportedDocxPackage package)
    {
        if (package.DocumentPath != "word/document.xml" || package.IsStrict)
            return false;
        if (NativeDocumentProfile.HasSnapshot(package) && NativeDocumentProfile.Read(package) is null)
            return false;
        var definitions = package.ReadRelated("styles");
        if (definitions is null || !definitions.Descendants(W + "style").Any(style => (string?)style.Attribute(W + "styleId") == "DiplomaGitText"))
            return false;
        return package.Body.Elements().All(element => element.Name == W + "sectPr" || IsNativeElement(element));
    }

    private static bool IsNativeElement(XElement element)
    {
        if (element.Attribute(WordDocumentFormatting.PageSections + "boundary") is not null) return true;
        if (element.Name == W + "tbl")
            return IsSimpleTable(element);
        if (element.Name == W + "sdt")
        {
            var tag = (string?)element.Element(W + "sdtPr")?.Element(W + "tag")?.Attribute(W + "val");
            if (tag == "DiplomaGitToc")
                return true;
            var children = element.Element(W + "sdtContent")?.Elements().ToArray();
            return tag is "DiplomaGitTableObject" or "DiplomaGitImageObject"
                && children is { Length: 2 } && children.All(IsNativeElement);
        }
        if (element.Name != W + "p")
            return false;
        var styleId = (string?)element.Element(W + "pPr")?.Element(W + "pStyle")?.Attribute(W + "val");
        if (styleId is null || !(styleId.StartsWith("DiplomaGit", StringComparison.Ordinal)
            || styleId.StartsWith("Heading", StringComparison.Ordinal)))
            return false;
        var textOnly = IsEditableParagraph(element, allowPageBreak: true);
        var supportedObject = element.Descendants(W + "footnoteReference").Any()
            || element.Descendants(XNamespace.Get("http://schemas.openxmlformats.org/drawingml/2006/main") + "blip").Count() == 1;
        var allowed = new HashSet<XName> { W + "pPr", W + "r", W + "rPr", W + "t", W + "tab", W + "br", W + "cr",
            W + "bookmarkStart", W + "bookmarkEnd", W + "proofErr", W + "lastRenderedPageBreak", W + "drawing", W + "footnoteReference" };
        return textOnly || supportedObject && !element.Descendants().Where(node => !node.Ancestors().Any(parent =>
                parent.Name == W + "pPr" || parent.Name == W + "rPr"))
            .Any(node => node.Name.Namespace == W && !allowed.Contains(node.Name)
                || node.Name.LocalName is "oMath" or "oMathPara" or "altChunk" or "sdt");
    }

    private static DocumentBlock? ReadCaptionedImportedObject(ImportedDocxPackage package, XElement element,
        ImportedDocxStyles resolver, XDocument? relationships, XDocument? numbering)
    {
        var tag = (string?)element.Element(W + "sdtPr")?.Element(W + "tag")?.Attribute(W + "val");
        if (tag is not ("DiplomaGitTableObject" or "DiplomaGitImageObject"))
            return null;
        var children = element.Element(W + "sdtContent")?.Elements().ToArray() ?? [];
        var caption = children.FirstOrDefault(child => (string?)child.Element(W + "pPr")?.Element(W + "pStyle")?.Attribute(W + "val")
            is "DiplomaGitFigureCaption" or "DiplomaGitTableCaption");
        var content = children.FirstOrDefault(child => child != caption);
        if (caption is null || content is null || children.Length != 2)
            return null;
        var result = content.Name == W + "tbl" && IsSimpleTable(content) ? ReadTable(content, resolver)
            : tag == "DiplomaGitImageObject" ? ReadImage(package, content, resolver, relationships, numbering) : null;
        if (result is null)
            return null;
        var runs = caption.Descendants(W + "r").ToArray();
        bool IsPrefix(XElement run) => (string?)run.Element(W + "rPr")?.Element(W + "rStyle")?.Attribute(W + "val")
            is "DiplomaGitCaptionNumber" or "DiplomaGitManualCaptionPrefix";
        return result with
        {
            IsReadOnly = (string?)element.Attribute(Dg + "editableObject") != "1",
            Caption = string.Concat(runs.Where(run => !IsPrefix(run)).Select(ReadText)),
            CaptionPrefix = runs.Where(IsPrefix).Select(ReadText).FirstOrDefault(),
            ImportedImageCaption = null
        };
    }
}
