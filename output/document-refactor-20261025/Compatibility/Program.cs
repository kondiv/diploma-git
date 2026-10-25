using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Infrastructure.Documents;

var baseline = new BaselineDocumentContentCodec();
var current = new OfficeImoDocumentContentCodec();
var output = Path.GetFullPath("output/document-refactor-20261025");
var fixture = File.ReadAllBytes("output/citations-tables-20261021/verification.docx");
var original = baseline.Read(fixture).Value;
AssertSameContent(original, current.Read(fixture).Value, "existing DOCX");

var rich = new DocumentContent { Blocks = [
    new() { Type = DocumentBlockType.TableOfContents, Text = "" },
    new() { Type = DocumentBlockType.StructuralHeading, Text = "ВВЕДЕНИЕ" },
    new() { Type = DocumentBlockType.Heading1, Text = "Глава" },
    new() { Type = DocumentBlockType.Heading2, Text = "Подраздел" },
    new() { Type = DocumentBlockType.Heading9, Text = "Глубокий заголовок" },
    new() { Type = DocumentBlockType.Paragraph, Text = "До ссылка\nпосле\tтекст", Bookmark = "target", Runs = [
        new() { Text = "До ", Bold = false },
        new() { Text = "ссылка", Link = "https://example.org", Bold = true },
        new() { Text = "\nпосле\tтекст" }
    ] },
    new() { Type = DocumentBlockType.NumberedList, Text = "Пункт", ListId = "list", ListLevel = 2, ListStartAt = 7 },
    new() { Type = DocumentBlockType.NumberedList, Text = "Следующий", ListId = "list", ListLevel = 2 },
    new() { Type = DocumentBlockType.LetteredList, Text = "Буква" },
    new() { Type = DocumentBlockType.UnorderedList, Text = "Маркер" },
    new() { Type = DocumentBlockType.Footnote, Text = "Текст сноски" },
    new() { Type = DocumentBlockType.PageBreak, Text = "" },
    ..original.Blocks
] };

var standard = DocumentStyleDefinition.Gost7322017();
var landscape = standard with { Layout = standard.Layout with {
    Page = standard.Layout.Page with { Size = PageSize.A3, Orientation = PageOrientation.Landscape },
    PageNumbering = standard.Layout.PageNumbering with { FirstNumberedPage = 3, StartAt = 5 }
} };
var cases = new[] { ("saved-document", original, standard), ("rich-document", rich, standard), ("landscape", rich, landscape) };
var results = new List<object>();

foreach (var (name, content, style) in cases)
{
    var expected = baseline.Write(content, style).Value;
    var actual = current.Write(content, style).Value;
    var expectedContent = baseline.Read(expected).Value;
    var actualContent = current.Read(actual).Value;
    AssertSameContent(expectedContent, actualContent, name);
    var expectedParts = ReadComparableParts(expected);
    var actualParts = ReadComparableParts(actual);
    var differences = expectedParts.Keys.Union(actualParts.Keys)
        .Where(part => expectedParts.GetValueOrDefault(part) != actualParts.GetValueOrDefault(part)).ToArray();
    File.WriteAllBytes(Path.Combine(output, name + "-before.docx"), expected);
    File.WriteAllBytes(Path.Combine(output, name + "-after.docx"), actual);
    if (differences.Length > 0)
        throw new InvalidOperationException(name + " XML differs: " + string.Join(", ", differences));

    results.Add(new { name, blocks = actualContent.Blocks.Count, xmlParts = actualParts.Count, equal = true });
    Console.WriteLine($"{name}: content and {actualParts.Count} XML parts match");
}

File.WriteAllText(Path.Combine(output, "compatibility.json"), JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));

static void AssertSameContent(DocumentContent expected, DocumentContent actual, string name)
{
    if (JsonSerializer.Serialize(expected) != JsonSerializer.Serialize(actual))
        throw new InvalidOperationException(name + " content differs");
}

static Dictionary<string, string> ReadComparableParts(byte[] bytes)
{
    using var stream = new MemoryStream(bytes);
    using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
    var parts = archive.Entries.Where(entry => entry.FullName.StartsWith("word/", StringComparison.Ordinal)
        && (entry.FullName.EndsWith(".xml", StringComparison.Ordinal) || entry.FullName.EndsWith(".rels", StringComparison.Ordinal)))
        .ToDictionary(entry => entry.FullName, entry => { using var source = entry.Open(); return XDocument.Load(source); });
    var relationships = new Dictionary<string, Dictionary<string, string>>();
    foreach (var (path, part) in parts.Where(part => part.Key.EndsWith(".rels", StringComparison.Ordinal)))
    {
        var sorted = part.Root!.Elements().OrderBy(element => (string?)element.Attribute("Type"))
            .ThenBy(element => (string?)element.Attribute("Target")).ToArray();
        relationships[path] = sorted.Select((element, index) => (id: (string)element.Attribute("Id")!, value: "relationship" + index))
            .ToDictionary(pair => pair.id, pair => pair.value);
    }

    XNamespace relationshipNamespace = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    var result = new Dictionary<string, string>();
    foreach (var (path, part) in parts)
    {
        var relationshipPath = path.EndsWith(".rels", StringComparison.Ordinal) ? path
            : path[..(path.LastIndexOf('/') + 1)] + "_rels/" + path[(path.LastIndexOf('/') + 1)..] + ".rels";
        relationships.TryGetValue(relationshipPath, out var ids);
        foreach (var attribute in part.Descendants().Attributes().ToArray())
        {
            if (attribute.Name.LocalName.StartsWith("rsid", StringComparison.Ordinal)) attribute.Value = "0";
            if (ids is not null && (attribute.Name.Namespace == relationshipNamespace
                || path.EndsWith(".rels", StringComparison.Ordinal) && attribute.Name.LocalName == "Id")
                && ids.TryGetValue(attribute.Value, out var replacement)) attribute.Value = replacement;
        }
        result[path] = part.ToString(SaveOptions.DisableFormatting);
    }
    return result;
}
