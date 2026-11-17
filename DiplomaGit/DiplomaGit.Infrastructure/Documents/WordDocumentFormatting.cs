// Применяет профиль оформления и записывает объекты редактора в пакет DOCX.
using System.IO.Compression;
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

/// <summary>Native WordprocessingML features missing from the OfficeIMO paragraph facade.</summary>
internal static partial class WordDocumentFormatting
{
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace Rel = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace Ct = "http://schemas.openxmlformats.org/package/2006/content-types";
    private static readonly XNamespace BlockIdentity = "urn:diplomagit:block:v1";
    private const string StylePrefix = "DiplomaGit";
    private const string TextRunStyle = "DiplomaGitText";
    private const string HeadingNumberStyle = "DiplomaGitHeadingNumber";

    internal static SemanticBlockStyleDefinition GetBlockStyle(DocumentStyleDefinition style, DocumentBlockType type) =>
        style.BlockStyles.Styles.FirstOrDefault(item => item.Kind.ToString() == type.ToString())
        ?? style.BlockStyles.Get(type switch
        {
            DocumentBlockType.Image => SemanticBlockKind.Figure,
            DocumentBlockType.TableOfContents => SemanticBlockKind.TocEntry1,
            _ when HeadingLevel(type) >= 0 => SemanticBlockKind.Heading4,
            _ => SemanticBlockKind.Body
        });

    private static int HeadingLevel(DocumentBlockType type)
    {
        var name = type.ToString();
        if (!name.StartsWith("Heading", StringComparison.Ordinal)
            || !int.TryParse(name[7..], out var level))
        {
            return -1;
        }

        return level - 1;
    }

    internal static byte[] Write(byte[] bytes, DocumentContent content, DocumentStyleDefinition? requestedStyle)
    {
        var style = requestedStyle ?? DocumentStyleDefinition.Gost7322017();
        using var stream = new MemoryStream();
        stream.Write(bytes);
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            var document = ReadXmlPart(zip, "word/document.xml");
            var body = document.Root!.Element(W + "body")!;
            var paragraphs = body.Elements(W + "p").ToArray();
            var definitions = ReadXmlPart(zip, "word/styles.xml");
            EnsureTextStyles(definitions);
            var relationships = ReadXmlPart(zip, "word/_rels/document.xml.rels");
            var numbering = new XDocument(new XElement(W + "numbering"));
            var blocks = content.Blocks.ToArray();
            if (paragraphs.Length != blocks.Length)
                throw new InvalidOperationException("Число абзацев DOCX не совпадает с числом блоков.");

            var nextNumberingId = WriteParagraphs(paragraphs, blocks, style, definitions, relationships, numbering);
            WriteBlockIdentities(document, paragraphs, blocks);

            WriteObjects(zip, body, paragraphs, blocks, style, relationships, definitions);
            WritePageSetupMetadata(document, content);
            ApplyLayout(zip, document, style.Layout,
                style.BlockStyles.Get(SemanticBlockKind.Body).Paragraph.Advanced.DefaultTabStopMm);
            var pagination = new ServerDocumentPaginator().Calculate(content, style);
            ApplyServerPagination(document, content, pagination);
            CacheContentsPageNumbers(document, pagination, style.Layout.PageNumbering);
            ApplyNumberedSection(zip, document, relationships, pagination, style.Layout.PageNumbering);
            if (content.Blocks.Any(block => block.PageSetup is not null)) ApplyPageSections(document, style);
            KeepRelatedContent(document);
            NormalizeOrder(document);
            NormalizeOrder(definitions);
            NativeDocumentProfile.Store(document, definitions, style);
            MaterializeTableContinuations(document, content, pagination);
            WriteXmlPart(zip, "word/document.xml", document);
            WriteXmlPart(zip, "word/styles.xml", definitions);
            WriteXmlPart(zip, "word/_rels/document.xml.rels", relationships);
            if (nextNumberingId > 0)
            {
                NormalizeOrder(numbering);
                WriteXmlPart(zip, "word/numbering.xml", numbering);
                EnsurePart(zip, relationships, "numbering", "numbering.xml", "application/vnd.openxmlformats-officedocument.wordprocessingml.numbering+xml");
                WriteXmlPart(zip, "word/_rels/document.xml.rels", relationships);
            }
        }
        return stream.ToArray();
    }

    private static void WriteBlockIdentities(XDocument document, XElement[] paragraphs, DocumentBlock[] blocks)
    {

        var root = document.Root!;
        const string prefix = "dgBlock";
        root.SetAttributeValue(XNamespace.Xmlns + prefix, BlockIdentity.NamespaceName);
        XNamespace compatibility = "http://schemas.openxmlformats.org/markup-compatibility/2006";
        var ignored = ((string?)root.Attribute(compatibility + "Ignorable") ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries).Append(prefix).Distinct();
        root.SetAttributeValue(compatibility + "Ignorable", string.Join(" ", ignored));
        for (var index = 0; index < blocks.Length; index++)
        {
            paragraphs[index].SetAttributeValue(BlockIdentity + "listParents", blocks[index].ListIncludeParentNumbers);
            if (blocks[index].BlockId is { } id)
                paragraphs[index].SetAttributeValue(BlockIdentity + "id", id.ToString("N"));
        }
    }

    private static string HeadingBase(DocumentBlockType type) => type switch
    {
        DocumentBlockType.StructuralHeading => "Heading1",
        DocumentBlockType.Heading1 or DocumentBlockType.Heading2 or DocumentBlockType.Heading3 or DocumentBlockType.Heading4 => type.ToString(),
        _ => "Normal"
    };

}
