using System.IO.Compression;
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    private static XDocument CreateFootnotesDocument()
    {
        return new XDocument(new XElement(W + "footnotes",
            new XElement(W + "footnote", new XAttribute(W + "type", "separator"), new XAttribute(W + "id", -1),
                new XElement(W + "p", new XElement(W + "r", new XElement(W + "separator")))),
            new XElement(W + "footnote", new XAttribute(W + "type", "continuationSeparator"), new XAttribute(W + "id", 0),
                new XElement(W + "p", new XElement(W + "r", new XElement(W + "continuationSeparator"))))));
    }

    private static void WriteFootnoteObject(XElement paragraph, string text, DocumentStyleDefinition style,
        XDocument footnotes, int noteId)
    {
        var note = StyledParagraph(text, style.BlockStyles.Get(SemanticBlockKind.Footnote).Paragraph);
        var markerStyle = new XElement(note.Element(W + "r")!.Element(W + "rPr")!);
        Set(markerStyle, "vertAlign", "superscript");
        note.Element(W + "pPr")!.AddAfterSelf(new XElement(W + "r", markerStyle, new XElement(W + "footnoteRef")));
        footnotes.Root!.Add(new XElement(W + "footnote", new XAttribute(W + "id", noteId), note));
        paragraph.Elements().Where(e => e.Name != W + "pPr").Remove();
        paragraph.Add(new XElement(W + "r", new XElement(W + "rPr", new XElement(W + "vertAlign", new XAttribute(W + "val", "superscript"))),
            new XElement(W + "footnoteReference", new XAttribute(W + "id", noteId))));
    }

    private static void SaveFootnotes(ZipArchive zip, XDocument relationships,
        XDocument footnotes, DocumentStyleDefinition style)
    {
        var layout = style.BlockStyles.Get(SemanticBlockKind.Footnote).Footnote!;
        var settings = ReadXmlPart(zip, "word/settings.xml");
        settings.Root!.Element(W + "footnotePr")?.Remove();
        settings.Root.Add(new XElement(W + "footnotePr",
            new XElement(W + "numFmt", new XAttribute(W + "val", layout.MarkerFormat == FootnoteMarkerFormat.Asterisk ? "chicago" : "decimal")),
            new XElement(W + "numRestart", new XAttribute(W + "val", layout.RestartEachPage ? "eachPage" : "continuous"))));
        NormalizeOrder(settings);
        WriteXmlPart(zip, "word/settings.xml", settings);
        NormalizeOrder(footnotes);
        WriteXmlPart(zip, "word/footnotes.xml", footnotes);
        EnsurePart(zip, relationships, "footnotes", "footnotes.xml", "application/vnd.openxmlformats-officedocument.wordprocessingml.footnotes+xml");
    }
}
