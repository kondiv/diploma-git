// Записывает профиль оформления в DOCX и проверяет его целостность при повторном импорте.
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

/// <summary>Снимок оформления для повторного импорта собственных файлов без потери настроек.</summary>
internal static class NativeDocumentProfile
{
    private static readonly XNamespace Profile = "urn:diplomagit:style-profile:v1";
    private static readonly XNamespace Compatibility = "http://schemas.openxmlformats.org/markup-compatibility/2006";
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    internal static void Store(
        XDocument document,
        XDocument styles,
        DocumentStyleDefinition definition)
    {
        var root = document.Root!;
        var prefix = "dgProfile";
        while (root.GetNamespaceOfPrefix(prefix) is { } existing && existing != Profile)
        {
            prefix += "x";
        }

        root.SetAttributeValue(XNamespace.Xmlns + prefix, Profile.NamespaceName);
        root.SetAttributeValue(Profile + "definition", JsonSerializer.Serialize(definition, Options));
        root.SetAttributeValue(Profile + "fingerprint", Fingerprint(document, styles));
        var ignored = ((string?)root.Attribute(Compatibility + "Ignorable") ?? "")
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Append(prefix)
            .Distinct();
        root.SetAttributeValue(Compatibility + "Ignorable", string.Join(" ", ignored));
    }

    internal static DocumentStyleDefinition? Read(ImportedDocxPackage package)
    {
        var root = package.Document.Root!;
        var json = (string?)root.Attribute(Profile + "definition");
        var styles = package.ReadRelated("styles");
        if (json is null || styles is null)
        {
            return null;
        }

        var storedFingerprint = (string?)root.Attribute(Profile + "fingerprint");
        var actualFingerprint = Fingerprint(package.Document, styles);
        if (storedFingerprint != actualFingerprint)
        {
            return null;
        }

        var definition = JsonSerializer.Deserialize<DocumentStyleDefinition>(json, Options)
            ?? throw new InvalidDataException("Профиль DOCX отсутствует.");
        DocumentDefinitionValidator.Validate(definition);
        return definition;
    }

    internal static bool HasSnapshot(ImportedDocxPackage package) =>
        package.Document.Root!.Attribute(Profile + "definition") is not null;

    private static string Fingerprint(XDocument document, XDocument styles)
    {
        var body = document.Root!.Element(ImportedDocxPackage.Word + "body")!;
        var canonicalContent = Canonical(body) + Canonical(styles.Root!);
        var contentBytes = Encoding.UTF8.GetBytes(canonicalContent);
        var hash = SHA256.HashData(contentBytes);

        return Convert.ToHexString(hash);
    }

    private static string Canonical(XElement element)
    {
        var result = new StringBuilder();
        AppendElement(element, result);
        return result.ToString();
    }

    private static void AppendElement(XElement element, StringBuilder result)
    {
        result.Append('E');
        result.Append(JsonSerializer.Serialize(element.Name.ToString()));

        var attributes = element.Attributes()
            .Where(attribute => !attribute.IsNamespaceDeclaration)
            .OrderBy(attribute => attribute.Name.ToString(), StringComparer.Ordinal);

        foreach (var attribute in attributes)
        {
            result.Append('A');
            result.Append(JsonSerializer.Serialize(attribute.Name.ToString()));
            result.Append(JsonSerializer.Serialize(attribute.Value));
        }

        foreach (var node in element.Nodes())
        {
            if (node is XElement child)
            {
                AppendElement(child, result);
            }
            else if (node is XText text && ShouldPreserveText(element, text))
            {
                result.Append('T');
                result.Append(JsonSerializer.Serialize(text.Value));
            }
        }

        result.Append('/');
    }

    private static bool ShouldPreserveText(XElement element, XText text)
    {
        return !string.IsNullOrWhiteSpace(text.Value)
            || element.Name == ImportedDocxPackage.Word + "t"
            || element.Name == ImportedDocxPackage.Word + "instrText";
    }
}
