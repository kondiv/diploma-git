// Проверяет таблицы, изображения и другие объекты содержимого документа.
using DiplomaGit.Application.Contracts.Documents.Models;

namespace DiplomaGit.Application.Documents.Validation;

internal static class DocumentObjectValidation
{
    internal static bool IsValid(DocumentBlock block, bool validateImageData = true)
    {
        if (block is null)
            return true; // NotNull has its own diagnostic.
        // Imported opaque objects are verified against the original package by UpdateImported.
        // Their image formats and table geometry are not restricted to the editor's creation subset.
        if (block.SourceId is not null && block.IsReadOnly)
            return true;
        if ((block.Type is DocumentBlockType.Table or DocumentBlockType.Image or DocumentBlockType.Footnote
            or DocumentBlockType.TableOfContents or DocumentBlockType.PageBreak) && block.Bookmark is not null)
            return false;
        if (block.Type == DocumentBlockType.Table)
            return block.Image is null && block.Text == string.Empty && block.Runs is null
                && block.Table?.Rows is { Count: >= 1 and <= 100 } rows
                && rows[0] is { Count: >= 1 and <= 20 }
                && rows.All(row => row is not null && row.Count == rows[0].Count
                    && row.All(cell => cell is not null && cell.Length <= 10000))
                && rows.Sum(row => row.Sum(cell => (long)cell.Length)) <= 200000;
        if (block.Type == DocumentBlockType.Image)
        {
            if (block.Table is not null || block.Text != string.Empty || block.Runs is not null
                || block.Image is not { } image || image.WidthMm is < 1 or > 500 || image.HeightMm is < 1 or > 500
                || image.AltText is null || image.AltText.Length > 1000
                || validateImageData && (image.DataBase64 is null || image.DataBase64.Length > 2_800_000))
                return false;
            if (!validateImageData)
            {
                return image.ContentType is "image/png" or "image/jpeg";
            }
            try
            {
                var bytes = Convert.FromBase64String(image.DataBase64);
                return bytes.Length is >= 8 and <= 2_097_152 && (image.ContentType switch
                {
                    "image/png" => bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
                    "image/jpeg" => bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255,
                    _ => false
                });
            }
            catch (FormatException) { return false; }
        }
        return block.Table is null && block.Image is null
            && (block.Type is not (DocumentBlockType.TableOfContents or DocumentBlockType.PageBreak)
                || block.Text == string.Empty && block.Runs is null);
    }
}
