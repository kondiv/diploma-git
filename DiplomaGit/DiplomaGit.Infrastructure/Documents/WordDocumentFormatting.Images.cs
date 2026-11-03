// Записывает изображения и их подписи в DOCX с размерами из профиля документа.
using System.IO.Compression;
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    private static void WriteImageObject(ZipArchive zip, XElement paragraph, DocumentImage image,
        int index, DocumentStyleDefinition style, XDocument relationships)
    {
        var pageWidth = style.Layout.Page.WidthMm ?? ((style.Layout.Page.Size, style.Layout.Page.Orientation) switch
        {
            (PageSize.A3, PageOrientation.Landscape) => 420m, (PageSize.A3, _) => 297m,
            (_, PageOrientation.Landscape) => 297m, _ => 210m
        });
        
        var maxWidth = (pageWidth - style.Layout.Page.MarginLeftMm - style.Layout.Page.MarginRightMm - style.Layout.Page.GutterMm)
            * (style.BlockStyles.Get(SemanticBlockKind.Figure).ObjectLayout?.MaxWidthPercent ?? 100) / 100;
        var drawing = AddImage(zip, relationships, image, index, maxWidth);

        paragraph.Elements().Where(e => e.Name != W + "pPr").Remove();
        paragraph.Element(W + "pPr")!.Elements(W + "ind").Remove();
        paragraph.Element(W + "pPr")!.Add(new XElement(W + "ind",
            new XAttribute(W + "left", 0), new XAttribute(W + "right", 0),
            new XAttribute(W + "firstLine", 0)));
        Set(paragraph.Element(W + "pPr")!, "jc", ToCamelCase(style.BlockStyles.Get(SemanticBlockKind.Figure).ObjectLayout?.Alignment ?? TextAlignment.Center));
        paragraph.Add(new XElement(W + "r", drawing));
    }

    private static XElement AddImage(
        ZipArchive zip,
        XDocument relationships,
        DocumentImage image,
        int index,
        decimal maxWidthMm)
    {
        var extension = image.ContentType == "image/png" ? ".png" : ".jpg";
        var file = "media/dg" + index + extension;
        var entry = zip.CreateEntry("word/" + file);

        using (var target = entry.Open())
        {
            target.Write(Convert.FromBase64String(image.DataBase64));
        }

        var relationshipId = "dgImage" + index;
        relationships.Root!.Add(new XElement(
            Rel + "Relationship",
            new XAttribute("Id", relationshipId),
            new XAttribute("Type", R.NamespaceName + "/image"),
            new XAttribute("Target", file)));

        var types = ReadXmlPart(zip, "[Content_Types].xml");
        types.Root!.Add(new XElement(
            Ct + "Override",
            new XAttribute("PartName", "/word/" + file),
            new XAttribute("ContentType", image.ContentType)));
        WriteXmlPart(zip, "[Content_Types].xml", types);

        var scale = Math.Min(1m, maxWidthMm / image.WidthMm);
        var width = ToIntegerString(image.WidthMm * scale * 36000);
        var height = ToIntegerString(image.HeightMm * scale * 36000);

        return CreateImageDrawing(image, relationshipId, index + 1, width, height);
    }

    private static XElement CreateImageDrawing(DocumentImage image, string relationshipId,
        int drawingId, string width, string height)
    {
        var extent = new XElement(Wp + "extent",
            new XAttribute("cx", width),
            new XAttribute("cy", height));
        
        var properties = new XElement(Wp + "docPr",
            new XAttribute("id", drawingId),
            new XAttribute("name", "Image"),
            new XAttribute("descr", image.AltText));
        
        var graphic = new XElement(A + "graphic",
            new XElement(A + "graphicData",
                new XAttribute("uri", Pic.NamespaceName),
                CreatePicture(relationshipId, width, height)));

        return new XElement(W + "drawing", new XElement(Wp + "inline", extent, properties, graphic));
    }

    private static XElement CreatePicture(string relationshipId, string width, string height)
    {
        var properties = new XElement(Pic + "nvPicPr",
            new XElement(Pic + "cNvPr", new XAttribute("id", 0), new XAttribute("name", "Image")),
            new XElement(Pic + "cNvPicPr"));
        
        var fill = new XElement(Pic + "blipFill",
            new XElement(A + "blip", new XAttribute(R + "embed", relationshipId)),
            new XElement(A + "stretch", new XElement(A + "fillRect")));
        
        var shape = new XElement(Pic + "spPr",
            new XElement(A + "xfrm",
                new XElement(A + "off", new XAttribute("x", 0), new XAttribute("y", 0)),
                new XElement(A + "ext", new XAttribute("cx", width), new XAttribute("cy", height))),
            new XElement(A + "prstGeom", new XAttribute("prst", "rect"), new XElement(A + "avLst")));

        return new XElement(Pic + "pic", properties, fill, shape);
    }
}
