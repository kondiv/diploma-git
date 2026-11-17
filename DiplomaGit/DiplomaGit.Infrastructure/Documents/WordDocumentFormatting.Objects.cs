using System.IO.Compression;
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    private static bool IsContentsTitle(DocumentBlock block) => block.Type == DocumentBlockType.StructuralHeading
        && block.Text.Trim().ToUpperInvariant() is "СОДЕРЖАНИЕ" or "ОГЛАВЛЕНИЕ";
    private static string ReadParagraphText(XElement element) =>
        string.Concat(element.Descendants(W + "r").Select(ReadText));
    private static readonly XNamespace A = 
        "http://schemas.openxmlformats.org/drawingml/2006/main";
    
    private static readonly XNamespace Wp =
        "http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing";
    
    private static readonly XNamespace Pic =
        "http://schemas.openxmlformats.org/drawingml/2006/picture";

    private static XElement StyledParagraph(string text, ParagraphStyleDefinition style)
    {
        var pPr = new XElement(W + "pPr");
        var rPr = new XElement(W + "rPr");
        ApplyParagraph(pPr, style);
        ApplyRun(rPr, style);
        return new XElement(W + "p", pPr, new XElement(W + "r", rPr, TextNodes(text)));
    }

    private static void WriteObjects(ZipArchive zip, XElement body, XElement[] paragraphs,
        DocumentBlock[] blocks, DocumentStyleDefinition style, XDocument relationships, XDocument definitions)
    {
        var footnotes = CreateFootnotesDocument();
        var noteId = 0;
        var imageIndex = 0;
        var sectionStyle = style;

        for (var index = 0; index < blocks.Length; index++)
        {
            var block = blocks[index];
            sectionStyle = DocumentSectionStyle.Apply(sectionStyle, block.PageSetup);
            var paragraph = paragraphs[index];

            switch (block.Type)
            {
                case DocumentBlockType.Table when block.Table is { } table:
                    var nativeTable = WriteTableObject(
                        zip,
                        paragraph,
                        table,
                        sectionStyle,
                        relationships,
                        availableWidthMm: null,
                        ref imageIndex);
                    ApplyManualAlignment(nativeTable, block);
                    foreach (var cellParagraph in nativeTable.Descendants(W + "p"))
                        ApplyManualAlignment(cellParagraph, block);
                    WrapCaption(nativeTable, block, blocks, index, style, definitions);
                    break;

                case DocumentBlockType.Image when block.Image is { } image:
                    WriteImageObject(zip, paragraph, image, imageIndex++, sectionStyle, relationships);
                    ApplyManualAlignment(paragraph, block);
                    WrapCaption(paragraph, block, blocks, index, style, definitions);
                    break;

                case DocumentBlockType.Footnote:
                    WriteFootnoteObject(paragraph, block.Text, style, footnotes, ++noteId);
                    break;

                case DocumentBlockType.PageBreak:
                    WritePageBreak(paragraph);
                    break;

                case DocumentBlockType.TableOfContents:
                    WriteContentsObject(paragraph, blocks, paragraphs, style, definitions);
                    break;
            }
        }

        if (noteId > 0)
            SaveFootnotes(zip, relationships, footnotes, style);
        
        if (body.Elements().LastOrDefault(e => e.Name != W + "sectPr")?.Name == W + "tbl")
            body.Element(W + "sectPr")!.AddBeforeSelf(new XElement(W + "p", new XElement(W + "pPr", new XElement(W + "pStyle", new XAttribute(W + "val", "DiplomaGitTableTail")))));
    }

    private static void WritePageBreak(XElement paragraph)
    {
        paragraph.Elements().Where(element => element.Name != W + "pPr").Remove();
        paragraph.Add(new XElement(W + "r", new XElement(W + "br", new XAttribute(W + "type", "page"))));
    }
}
