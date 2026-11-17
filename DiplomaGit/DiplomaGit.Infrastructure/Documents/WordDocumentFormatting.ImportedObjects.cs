using System.IO.Compression;
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    internal static XElement CreateImportedObject(ZipArchive zip, DocumentBlock block,
        DocumentBlock[] blocks, int index, DocumentStyleDefinition style,
        XDocument relationships, XDocument definitions, int imageIndex)
    {
        var kind = block.Image is not null ? SemanticBlockKind.Figure : SemanticBlockKind.Table;
        var paragraph = StyledParagraph("", style.BlockStyles.Get(kind).Paragraph);
        var container = new XElement(W + "body", paragraph);
        XElement element;
        if (block.Image is { } image)
        {
            WriteImageObject(zip, paragraph, image, imageIndex, style, relationships);
            element = paragraph;
        }
        else if (block.Table is { } table)
        {
            element = WriteTableObject(zip, paragraph, table, style, relationships, null, ref imageIndex);
        }
        else throw new InvalidDataException("Неподдерживаемый объект импорта.");
        ApplyManualAlignment(element, block);
        WrapCaption(element, block, blocks, index, style, definitions);
        return container.Elements().First();
    }
}
