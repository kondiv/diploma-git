// Преобразует пространства имён Strict и Transitional внутри пакета DOCX.
using System.Xml.Linq;

namespace DiplomaGit.Infrastructure.Documents;

/// <summary>Normalizes namespace names in the editor projection, retaining the original Strict/Transitional dialect on save.</summary>
internal static class ImportedDocxNamespaces
{
    internal const string StrictWord = "http://purl.oclc.org/ooxml/wordprocessingml/main";
    private static readonly (string Strict, string Transitional)[] Namespaces =
    [
        (StrictWord, "http://schemas.openxmlformats.org/wordprocessingml/2006/main"),
        ("http://purl.oclc.org/ooxml/officeDocument/relationships", "http://schemas.openxmlformats.org/officeDocument/2006/relationships"),
        ("http://purl.oclc.org/ooxml/drawingml/main", "http://schemas.openxmlformats.org/drawingml/2006/main"),
        ("http://purl.oclc.org/ooxml/drawingml/wordprocessingDrawing", "http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing"),
        ("http://purl.oclc.org/ooxml/drawingml/picture", "http://schemas.openxmlformats.org/drawingml/2006/picture")
    ];

    internal static XDocument Convert(XDocument document, bool toStrict = false)
    {
        var result = new XDocument(document);
        var mapping = Namespaces.ToDictionary(pair => toStrict ? pair.Transitional : pair.Strict,
            pair => toStrict ? pair.Strict : pair.Transitional);
        foreach (var element in result.Descendants())
        {
            if (mapping.TryGetValue(element.Name.NamespaceName, out var elementNamespace))
                element.Name = XName.Get(element.Name.LocalName, elementNamespace);
            foreach (var attribute in element.Attributes().ToArray())
            {
                if (attribute.IsNamespaceDeclaration && mapping.TryGetValue(attribute.Value, out var declaredNamespace))
                    attribute.Value = declaredNamespace;
                else if (mapping.TryGetValue(attribute.Name.NamespaceName, out var attributeNamespace))
                {
                    var value = attribute.Value;
                    var name = XName.Get(attribute.Name.LocalName, attributeNamespace);
                    attribute.Remove();
                    element.SetAttributeValue(name, value);
                }
                else if (attribute.Name.LocalName == "Type")
                {
                    foreach (var (source, target) in mapping)
                    {
                        if (!attribute.Value.StartsWith(source + "/", StringComparison.Ordinal))
                            continue;
                        attribute.Value = target + attribute.Value[source.Length..];
                        break;
                    }
                }
            }
        }
        return result;
    }
}
