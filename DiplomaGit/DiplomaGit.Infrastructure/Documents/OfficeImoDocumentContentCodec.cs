using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Documents;
using ErrorOr;
using OfficeIMO.Word;

namespace DiplomaGit.Infrastructure.Documents;

public sealed class OfficeImoDocumentContentCodec : IDocumentContentCodec
{
    public ErrorOr<byte[]> Write(DocumentContent content)
    {
        try
        {
            using var document = WordDocument.Create();
            foreach (var block in content.Blocks)
            {
                var paragraph = document.AddParagraph(block.Text);
                paragraph.Style = block.Type switch
                {
                    DocumentBlockType.Paragraph => WordParagraphStyles.Normal,
                    DocumentBlockType.Heading1 => WordParagraphStyles.Heading1,
                    DocumentBlockType.Heading2 => WordParagraphStyles.Heading2,
                    _ => throw new ArgumentOutOfRangeException(
                        nameof(content),
                        block.Type,
                        "Неизвестный тип блока документа.")
                };
            }

            return document.ToBytes();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return DocumentErrors.InvalidStoredContent;
        }
    }

    public ErrorOr<DocumentContent> Read(byte[] content)
    {
        try
        {
            using var input = new MemoryStream(content, writable: false);
            using var document = WordDocument.Load(input);
            var blocks = document.Paragraphs
                .Select(paragraph => new DocumentBlock
                {
                    Type = paragraph.Style switch
                    {
                        WordParagraphStyles.Heading1 => DocumentBlockType.Heading1,
                        WordParagraphStyles.Heading2 => DocumentBlockType.Heading2,
                        _ => DocumentBlockType.Paragraph
                    },
                    Text = paragraph.Text
                })
                .ToArray();

            return new DocumentContent { Blocks = blocks };
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return DocumentErrors.InvalidStoredContent;
        }
    }
}
