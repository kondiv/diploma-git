using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    private static void EnsurePart(ZipArchive zip, XDocument relationships, string type, string target, string contentType)
    {
        var relationshipType = R.NamespaceName + "/" + type;
        var relationshipExists = relationships.Root!.Elements()
            .Any(relationship => (string?)relationship.Attribute("Type") == relationshipType);

        if (!relationshipExists)
        {
            relationships.Root.Add(new XElement(Rel + "Relationship",
                new XAttribute("Id", "dg" + type),
                new XAttribute("Type", relationshipType),
                new XAttribute("Target", target)));
        }

        var types = ReadXmlPart(zip, "[Content_Types].xml");
        var partName = "/word/" + target;
        var contentTypeExists = types.Root!.Elements()
            .Any(part => (string?)part.Attribute("PartName") == partName);

        if (!contentTypeExists)
        {
            types.Root.Add(new XElement(Ct + "Override",
                new XAttribute("PartName", partName),
                new XAttribute("ContentType", contentType)));
        }

        WriteXmlPart(zip, "[Content_Types].xml", types);
    }

    private static XDocument ReadXmlPart(ZipArchive zip, string path)
    {
        var entry = zip.GetEntry(path)
            ?? throw new InvalidDataException($"Отсутствует {path}.");

        using var source = entry.Open();
        return XDocument.Load(source);
    }

    private static XDocument? ReadOptionalXmlPart(ZipArchive archive, string path)
    {
        return archive.GetEntry(path) is null ? null : ReadXmlPart(archive, path);
    }

    private static void WriteXmlPart(ZipArchive zip, string path, XDocument value)
    {
        zip.GetEntry(path)?.Delete();
        using var target = zip.CreateEntry(path).Open();
        value.Save(target);
    }

    private static void Set(XElement parent, string name, object value)
    {
        parent.Element(W + name)?.Remove();
        parent.Add(new XElement(W + name, new XAttribute(W + "val", value)));
    }

    private static void Toggle(XElement parent, string name, bool value) => Set(parent, name, value ? "1" : "0");
    private static string ToIntegerString(decimal value) =>
        Math.Round(value, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture);
    private static string MillimetersToTwips(decimal mm) => ToIntegerString(mm * 1440m / 25.4m);
    private static string ToCamelCase<T>(T value) where T : Enum =>
        char.ToLowerInvariant(value.ToString()[0]) + value.ToString()[1..];

    private static string ToTabLeaderValue(TabLeader leader) => leader switch
    {
        TabLeader.Dots => "dot",
        TabLeader.Dashes => "hyphen",
        TabLeader.Line => "underscore",
        _ => "none"
    };

    private static void NormalizeOrder(XDocument document)
    {
        // Let the installed Open XML SDK order properties against the actual schema.
        foreach (var element in document.Descendants().Where(item => item.Name.Namespace == W
            && item.Name.LocalName is "pPr" or "rPr" or "sectPr" or "settings").Reverse().ToArray())
        {
            DocumentFormat.OpenXml.OpenXmlCompositeElement typed = element.Name.LocalName switch
            {
                "pPr" => new DocumentFormat.OpenXml.Wordprocessing.ParagraphProperties(element.ToString()),
                "rPr" => new DocumentFormat.OpenXml.Wordprocessing.RunProperties(element.ToString()),
                "sectPr" => new DocumentFormat.OpenXml.Wordprocessing.SectionProperties(element.ToString()),
                _ => new DocumentFormat.OpenXml.Wordprocessing.Settings(element.ToString())
            };
            var children = typed.ChildElements.ToArray();
            typed.RemoveAllChildren();
            foreach (var child in children)
                typed.AddChild(child, throwOnError: true);
            element.ReplaceWith(XElement.Parse(typed.OuterXml));
        }
    }
}
