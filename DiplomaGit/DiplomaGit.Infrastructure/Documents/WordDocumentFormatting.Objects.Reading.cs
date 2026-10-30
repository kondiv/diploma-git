// Восстанавливает объекты документа из OOXML без преобразования серверных разрывов в пользовательские блоки.
using System.IO.Compression;
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    private static DocumentBlock? ReadObject(ZipArchive archive, XElement element, XDocument relationships)
    {
        var tag = (string?)element.Element(W + "sdtPr")?.Element(W + "tag")?.Attribute(W + "val");
        if (tag is "DiplomaGitTableObject" or "DiplomaGitImageObject")
            return ReadCaptionedObject(archive, element, relationships) with { BlockId = ReadBlockId(element) };

        if (element.Name == W + "tbl")
            return ReadTableObject(element) with { BlockId = ReadBlockId(element) };

        if (tag == "DiplomaGitToc")
            return new DocumentBlock { BlockId = ReadBlockId(element), Type = DocumentBlockType.TableOfContents, Text = string.Empty };

        if (element.Descendants(W + "footnoteReference").FirstOrDefault() is { } reference)
            return ReadFootnoteObject(archive, reference) with { BlockId = ReadBlockId(element) };

        if (element.Descendants(W + "br").Any(lineBreak => (string?)lineBreak.Attribute(W + "type") == "page"
            && lineBreak.Attribute(Pagination + "generated") is null))
            return new DocumentBlock { BlockId = ReadBlockId(element), Type = DocumentBlockType.PageBreak, Text = string.Empty };

        if (element.Descendants(A + "blip").FirstOrDefault() is { } imageReference)
            return ReadImageObject(archive, element, imageReference, relationships) with { BlockId = ReadBlockId(element) };

        return null;
    }

    private static DocumentBlock ReadCaptionedObject(ZipArchive archive, XElement wrapper, XDocument relationships)
    {
        var children = wrapper.Element(W + "sdtContent")!.Elements().ToArray();
        var content = children.First(child => !IsCaptionParagraph(child));
        var result = ReadObject(archive, content, relationships)!;
        var caption = children.First(child => child != content);
        var runs = caption.Descendants(W + "r").ToArray();
        var manualPrefix = string.Concat(runs.Where(IsManualCaptionPrefix).Select(ReadText));
        var captionText = string.Concat(runs.Where(run => !IsCaptionPrefix(run)).Select(ReadText));

        return result with
        {
            Caption = captionText,
            CaptionPrefix = manualPrefix.Length > 0 ? manualPrefix : null
        };
    }

    private static bool IsCaptionParagraph(XElement paragraph) =>
        ReadStyleId(paragraph) is "DiplomaGitTableCaption" or "DiplomaGitFigureCaption";

    private static bool IsManualCaptionPrefix(XElement run) =>
        ReadRunStyleId(run) == "DiplomaGitManualCaptionPrefix";

    private static bool IsCaptionPrefix(XElement run) =>
        ReadRunStyleId(run) is "DiplomaGitCaptionNumber" or "DiplomaGitManualCaptionPrefix";

    private static string? ReadRunStyleId(XElement run) =>
        (string?)run.Element(W + "rPr")?.Element(W + "rStyle")?.Attribute(W + "val");

    private static DocumentBlock ReadTableObject(XElement table)
    {
        var rows = table.Elements(W + "tr")
            .Select(row => (IReadOnlyList<string>)row.Elements(W + "tc")
                .Select(cell => string.Join("\n", cell.Elements(W + "p").Select(ReadParagraphText)))
                .ToArray())
            .ToArray();
        var hasHeaderRow = (string?)table.Element(W + "tblPr")?.Element(W + "tblLook")?.Attribute(W + "firstRow") == "1"
            || table.Element(W + "tr")?.Element(W + "trPr")?.Element(W + "tblHeader") is not null;

        return new DocumentBlock
        {
            Type = DocumentBlockType.Table,
            Text = string.Empty,
            Table = new DocumentTable { Rows = rows, HeaderRow = hasHeaderRow }
        };
    }

    private static DocumentBlock ReadFootnoteObject(ZipArchive archive, XElement reference)
    {
        var footnotes = ReadXmlPart(archive, "word/footnotes.xml");
        var footnoteId = (string?)reference.Attribute(W + "id");
        var footnote = footnotes.Root!.Elements(W + "footnote")
            .Single(element => (string?)element.Attribute(W + "id") == footnoteId);

        return new DocumentBlock { Type = DocumentBlockType.Footnote, Text = ReadParagraphText(footnote) };
    }

    private static DocumentBlock ReadImageObject(ZipArchive archive, XElement element,
        XElement imageReference, XDocument relationships)
    {
        var relationshipId = (string?)imageReference.Attribute(R + "embed");
        var relationship = relationships.Root!.Elements()
            .Single(entry => (string?)entry.Attribute("Id") == relationshipId);
        var target = (string)relationship.Attribute("Target")!;
        var path = target.StartsWith('/') ? target[1..] : "word/" + target;

        using var source = archive.GetEntry(path)!.Open();
        using var bytes = new MemoryStream();
        source.CopyTo(bytes);

        var extent = element.Descendants(Wp + "extent").First();
        var description = (string?)element.Descendants(Wp + "docPr").FirstOrDefault()?.Attribute("descr");

        return new DocumentBlock
        {
            Type = DocumentBlockType.Image,
            Text = string.Empty,
            Image = new DocumentImage
            {
                DataBase64 = Convert.ToBase64String(bytes.ToArray()),
                ContentType = path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg",
                AltText = description ?? string.Empty,
                WidthMm = decimal.Round((decimal)extent.Attribute("cx")! / 36000, 4),
                HeightMm = decimal.Round((decimal)extent.Attribute("cy")! / 36000, 4)
            }
        };
    }
}
