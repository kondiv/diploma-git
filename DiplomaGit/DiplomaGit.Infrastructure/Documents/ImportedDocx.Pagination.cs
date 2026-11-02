// Восстанавливает разрывы страниц и связь подписей с изображениями и листингами.
using System.Xml.Linq;
using System.Text.RegularExpressions;
using DiplomaGit.Application.Contracts.Documents.Models;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class ImportedDocx
{
    private static bool HasTrailingPageBreak(XElement paragraph)
    {
        if (!IsEditableParagraph(paragraph, allowPageBreak: true))
            return false;
        var content = paragraph.Descendants().Where(node => node.Name == W + "t"
            || node.Name == W + "br" || node.Name == W + "tab" || node.Name == W + "cr").ToArray();
        var breaks = content.Where(node => node.Name == W + "br" && (string?)node.Attribute(W + "type") == "page").ToArray();
        return breaks.Length == 1 && content.LastOrDefault(node => node.Name != W + "t" || node.Value.Length > 0) == breaks[0];
    }

    private static DocumentBlock ReadParagraphBeforePageBreak(
        XElement paragraph, ImportedDocxStyles resolver, XDocument? relationships, XDocument? numbering)
    {
        var preview = new XElement(paragraph);
        preview.Descendants(W + "br").Where(node => (string?)node.Attribute(W + "type") == "page").Remove();
        // Keep the canonical paragraph protected: text editing must not drop its embedded break.
        return ReadParagraph(preview, resolver, relationships, numbering) with
        {
            IsReadOnly = true,
            PageBreakAfter = true
        };
    }

    private static void KeepImagesWithCaptions(List<DocumentBlock> blocks)
    {
        for (var index = 0; index + 1 < blocks.Count; index++)
        {
            var image = blocks[index];
            var next = blocks[index + 1];
            if (image.Type != DocumentBlockType.Image || image.ImportedImageCaption is not null
                || next.Type != DocumentBlockType.Paragraph || next.Formatting?.PageBreakBefore == true)
                continue;
            // External files often have no Caption style. Recognize the explicit caption label,
            // only when it is immediately adjacent to its image.
            if (Regex.IsMatch(next.Text, @"^\s*(Рисунок|Рис\.|Figure|Fig\.)\s*\d", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                blocks[index] = image with
                {
                    KeepWithNextBlock = true
                };
        }
    }

    private static void KeepListingCaptionsWithCode(List<DocumentBlock> blocks)
    {
        for (var index = 0; index + 1 < blocks.Count; index++)
        {
            var caption = blocks[index];
            var code = blocks[index + 1];
            if (caption.Type != DocumentBlockType.Paragraph || caption.PageBreakAfter
                || code.Type != DocumentBlockType.Table)
                continue;

            if (Regex.IsMatch(caption.Text, @"^\s*(Листинг|Listing)\s+\d", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                blocks[index] = caption with
                {
                    KeepWithNextBlock = true
                };
        }
    }

    private static void KeepTableCaptionsWithTables(List<DocumentBlock> blocks)
    {
        for (var index = 0; index + 1 < blocks.Count; index++)
        {
            var caption = blocks[index];
            var table = blocks[index + 1];
            if (caption.Type != DocumentBlockType.Paragraph || caption.PageBreakAfter
                || table.Type != DocumentBlockType.Table)
                continue;

            if (Regex.IsMatch(caption.Text, @"^\s*(Таблица|Table)\s+\d", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                blocks[index] = caption with
                {
                    KeepWithNextBlock = true
                };
        }
    }
}
