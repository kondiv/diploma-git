// Читает и сохраняет части DOCX с ограничениями размера и без сетевых запросов.
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using DiplomaGit.Application.Documents;
using DiplomaGit.Application.Contracts.Documents.Models;

namespace DiplomaGit.Infrastructure.Documents;

/// <summary>Обеспечивает доступ к исходному пакету с ограничениями размера и без загрузки внешних ресурсов.</summary>
internal sealed class ImportedDocxPackage : IDisposable
{
    internal static readonly XNamespace Word = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    internal static readonly XNamespace Import = "urn:diplomagit:docx-import:v1";
    private static readonly XNamespace Compatibility = "http://schemas.openxmlformats.org/markup-compatibility/2006";
    private readonly MemoryStream stream = new();
    private readonly ZipArchive archive;
    private readonly bool isStrict;
    internal bool IsStrict => isStrict;

    internal XDocument Document
    {
        get;
    }
    internal string DocumentPath
    {
        get;
    }
    private string RelationshipsPath
    {
        get
        {
            var directory = Path.GetDirectoryName(DocumentPath)?.Replace('\\', '/');
            var prefix = string.IsNullOrEmpty(directory) ? "" : directory + "/";
            return prefix + "_rels/" + Path.GetFileName(DocumentPath) + ".rels";
        }
    }
    internal XElement Body => Document.Root?.Element(Word + "body")
        ?? throw new InvalidDataException("DOCX body отсутствует.");
    internal bool IsImported => (string?)Document.Root?.Attribute(Import + "imported") == "1";

    internal ImportedDocxPackage(byte[] bytes)
    {
        stream.Write(bytes);
        stream.Position = 0;
        try
        {
            archive = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true);
            ValidateArchiveLimits();

            DocumentPath = FindDocumentPath();
            var original = ReadRaw(DocumentPath) ?? throw new InvalidDataException("Не DOCX.");
            isStrict = original.Root?.Name.NamespaceName == ImportedDocxNamespaces.StrictWord;
            Document = ImportedDocxNamespaces.Convert(original);
            WordDocumentFormatting.RestoreTableContinuations(Document);

            ValidateMainPart();
            ImportedTableContinuations.Restore(Document);
        }
        catch
        {
            archive?.Dispose();
            stream.Dispose();
            throw;
        }
    }

    private void ValidateArchiveLimits()
    {
        var entries = archive.Entries;
        if (entries.Count > DocumentImportLimits.MaxEntries
            || entries.Sum(entry => entry.Length) > DocumentImportLimits.MaxExpandedBytes)
        {
            throw new InvalidDataException("Превышены ограничения импорта.");
        }

        var uniqueEntryCount = entries
            .Select(entry => entry.FullName)
            .Distinct(StringComparer.Ordinal)
            .Count();
        var containsMacros = entries.Any(entry =>
            entry.FullName.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase));

        if (uniqueEntryCount != entries.Count || containsMacros)
        {
            throw new InvalidDataException("Превышены ограничения импорта.");
        }
    }

    private string FindDocumentPath()
    {
        var relationships = ReadRaw("_rels/.rels");
        var mainRelationship = relationships?.Root?.Elements().FirstOrDefault(relationship =>
            ((string?)relationship.Attribute("Type"))?.EndsWith("/officeDocument", StringComparison.Ordinal) == true);

        if (mainRelationship is null || (string?)mainRelationship.Attribute("TargetMode") == "External")
        {
            throw new InvalidDataException("Отсутствует основная часть DOCX.");
        }

        var target = (string)mainRelationship.Attribute("Target")!;
        return ResolveTarget("", target);
    }

    private void ValidateMainPart()
    {
        const string expectedContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml";
        var types = Read("[Content_Types].xml")?.Root;
        var mainPartType = types?.Elements().FirstOrDefault(part =>
            (string?)part.Attribute("PartName") == "/" + DocumentPath);

        if (mainPartType is null)
        {
            var extension = Path.GetExtension(DocumentPath).TrimStart('.');
            mainPartType = types?.Elements().FirstOrDefault(part =>
                (string?)part.Attribute("Extension") == extension);
        }

        var contentType = (string?)mainPartType?.Attribute("ContentType");
        if (Document.Root?.Name != Word + "document" || contentType != expectedContentType)
        {
            throw new InvalidDataException("Некорректный DOCX.");
        }
    }

    internal XDocument? Read(string path)
    {
        var document = ReadRaw(path);
        return document is null ? null : ImportedDocxNamespaces.Convert(document);
    }

    internal XDocument? DocumentRelationships() => Read(RelationshipsPath);

    internal XDocument? ReadRelated(string kind)
    {
        var relationship = DocumentRelationships()?.Root?.Elements().FirstOrDefault(item =>
            ((string?)item.Attribute("Type"))?.EndsWith("/" + kind, StringComparison.Ordinal) == true);
        if (relationship is null || (string?)relationship.Attribute("TargetMode") == "External")
            return null;
        return Read(ResolveTarget(DocumentPath, (string)relationship.Attribute("Target")!));
    }

    internal static string ResolveTarget(string source, string target)
    {
        var uri = new Uri(new Uri("https://package/" + source), target);
        if (uri.Host != "package" || uri.Scheme != "https")
            throw new InvalidDataException("Некорректная ссылка части DOCX.");
        return Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
    }

    private XDocument? ReadRaw(string path)
    {
        var entry = archive.GetEntry(path);
        if (entry is null)
            return null;
        using var source = entry.Open();
        using var reader = XmlReader.Create(source, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = DocumentImportLimits.MaxExpandedBytes
        });
        return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
    }

    internal byte[]? ReadBytes(string path)
    {
        var entry = archive.GetEntry(path);
        if (entry is null)
            return null;
        using var source = entry.Open();
        using var result = new MemoryStream();
        source.CopyTo(result);
        return result.ToArray();
    }

    internal string HyperlinkId(string target)
    {
        var path = RelationshipsPath;
        XNamespace rel = "http://schemas.openxmlformats.org/package/2006/relationships";
        const string type = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink";
        var relationships = Read(path) ?? new XDocument(new XElement(rel + "Relationships"));
        var existing = relationships.Root!.Elements().FirstOrDefault(item =>
            (string?)item.Attribute("Type") == type && (string?)item.Attribute("Target") == target);
        if (existing is not null)
            return (string)existing.Attribute("Id")!;
        var id = "dg" + Guid.NewGuid().ToString("N");
        relationships.Root.Add(new XElement(rel + "Relationship", new XAttribute("Id", id),
            new XAttribute("Type", type), new XAttribute("Target", target), new XAttribute("TargetMode", "External")));
        archive.GetEntry(path)?.Delete();
        using var output = archive.CreateEntry(path).Open();
        (isStrict ? ImportedDocxNamespaces.Convert(relationships, toStrict: true) : relationships).Save(output);
        return id;
    }

    internal void MarkImported()
    {
        var root = Document.Root!;
        var prefix = "dgImport";
        while (root.GetNamespaceOfPrefix(prefix) is { } existing && existing != Import)
            prefix += "x";
        root.SetAttributeValue(XNamespace.Xmlns + prefix, Import.NamespaceName);
        root.SetAttributeValue(Import + "imported", "1");
        var ignored = ((string?)root.Attribute(Compatibility + "Ignorable") ?? "")
            .Split(' ', StringSplitOptions.RemoveEmptyEntries).Append(prefix).Distinct();
        root.SetAttributeValue(Compatibility + "Ignorable", string.Join(" ", ignored));
        foreach (var element in Body.Elements().Where(element => element.Name != Word + "sectPr"))
            element.SetAttributeValue(Import + "id", Guid.NewGuid().ToString("N"));
    }

    internal void ClearImportMetadata()
    {
        Document.Root!.Attribute(Import + "imported")?.Remove();
        foreach (var attribute in Body.DescendantsAndSelf().Attributes().Where(attribute => attribute.Name.Namespace == Import).ToArray())
            attribute.Remove();
    }

    internal XElement CreateObject(DocumentBlock block, DocumentBlock[] blocks, int index,
        DiplomaGit.Domain.Documents.DocumentStyleDefinition style)
    {
        var relationships = DocumentRelationships() ?? new XDocument(new XElement(
            XNamespace.Get("http://schemas.openxmlformats.org/package/2006/relationships") + "Relationships"));
        var stylesRelationship = relationships.Root!.Elements().FirstOrDefault(item =>
            ((string?)item.Attribute("Type"))?.EndsWith("/styles", StringComparison.Ordinal) == true);
        if (stylesRelationship is null) throw new InvalidDataException("Отсутствует часть стилей DOCX.");
        var stylesPath = ResolveTarget(DocumentPath, (string)stylesRelationship.Attribute("Target")!);
        var definitions = Read(stylesPath)!;
        var imageIndex = Document.Descendants().Where(element => element.Name.LocalName == "docPr")
            .Select(element => int.TryParse((string?)element.Attribute("id"), out var id) ? id : 0).DefaultIfEmpty().Max() + 1;
        while (archive.GetEntry($"word/media/dg{imageIndex}.png") is not null
            || archive.GetEntry($"word/media/dg{imageIndex}.jpg") is not null
            || relationships.Root.Elements().Any(item => (string?)item.Attribute("Id") == $"dgImage{imageIndex}")) imageIndex++;
        var previousIds = relationships.Root.Elements().Select(item => (string?)item.Attribute("Id")).ToHashSet();
        var result = WordDocumentFormatting.CreateImportedObject(archive, block, blocks, index, style,
            relationships, definitions, imageIndex);
        foreach (var relationship in relationships.Root.Elements().Where(item => !previousIds.Contains((string?)item.Attribute("Id"))))
        {
            if ((string?)relationship.Attribute("TargetMode") == "External") continue;
            var target = (string?)relationship.Attribute("Target");
            if (target is not null)
                relationship.SetAttributeValue("Target", new Uri("https://package/" + DocumentPath)
                    .MakeRelativeUri(new Uri("https://package/word/" + target)).ToString());
        }
        SaveXml(RelationshipsPath, relationships);
        SaveXml(stylesPath, definitions);
        result.SetAttributeValue(Import + "id", Guid.NewGuid().ToString("N"));
        result.SetAttributeValue(Import + "editableObject", "1");
        return result;
    }

    private void SaveXml(string path, XDocument document)
    {
        archive.GetEntry(path)?.Delete();
        using var output = archive.CreateEntry(path).Open();
        (isStrict ? ImportedDocxNamespaces.Convert(document, toStrict: true) : document).Save(output);
    }

    internal byte[] Save()
    {
        WordDocumentFormatting.KeepRelatedContent(Document);
        WordDocumentFormatting.FinalizeTableContinuations(Document);
        archive.GetEntry(DocumentPath)!.Delete();
        using (var target = archive.CreateEntry(DocumentPath).Open())
            (isStrict ? ImportedDocxNamespaces.Convert(Document, toStrict: true) : Document).Save(target, SaveOptions.DisableFormatting);
        archive.Dispose();
        return stream.ToArray();
    }

    public void Dispose()
    {
        archive.Dispose();
        stream.Dispose();
    }
}
