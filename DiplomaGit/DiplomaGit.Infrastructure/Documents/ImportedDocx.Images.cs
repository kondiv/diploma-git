// Извлекает изображения, их размеры и оформление из исходного DOCX.
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class ImportedDocx
{
    private static DocumentBlock? ReadImage(ImportedDocxPackage package, XElement element,
        ImportedDocxStyles resolver, XDocument? relationships, XDocument? numbering)
    {
        var references = element.Descendants().Where(item => item.Name.LocalName == "blip").ToArray();
        if (references.Length != 1)
            return null;
        var relationshipId = (string?)references[0].Attribute(R + "embed");
        if (relationshipId is null)
            return null;
        var relationship = package.DocumentRelationships()?.Root?.Elements()
            .FirstOrDefault(item => (string?)item.Attribute("Id") == relationshipId);
        if (relationship is null || (string?)relationship.Attribute("TargetMode") == "External")
            return null;
        var target = (string?)relationship.Attribute("Target");
        if (target is null)
            return null;
        var path = ImportedDocxPackage.ResolveTarget(package.DocumentPath, target);
        var bytes = package.ReadBytes(path);
        if (bytes is null)
            return null;
        var mime = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            _ => null
        };
        if (mime is null)
            return null;
        var extent = element.Descendants().FirstOrDefault(item => item.Name.LocalName == "extent");
        if (!decimal.TryParse((string?)extent?.Attribute("cx"), out var width)
            || !decimal.TryParse((string?)extent?.Attribute("cy"), out var height))
            return null;
        var paragraph = ReadParagraph(element, resolver, relationships, numbering);
        var captionText = paragraph.Text.Trim('\r', '\n');
        var captionStart = paragraph.Text.Length - paragraph.Text.TrimStart('\r', '\n').Length;
        var offset = 0;
        var captionRuns = (paragraph.Runs ?? []).Select(run =>
        {
            var start = Math.Clamp(captionStart - offset, 0, run.Text.Length);
            var end = Math.Clamp(captionStart + captionText.Length - offset, 0, run.Text.Length);
            offset += run.Text.Length;
            return run with
            {
                Text = run.Text[start..end]
            };
        }).Where(run => run.Text.Length > 0).ToArray();
        var firstText = element.Descendants(W + "t").FirstOrDefault();
        var drawing = element.Descendants(W + "drawing").FirstOrDefault();
        return new DocumentBlock
        {
            Type = DocumentBlockType.Image,
            Text = "",
            IsReadOnly = (string?)element.Attribute(Dg + "editableObject") != "1",
            Formatting = paragraph.Formatting,
            ImportedImageCaption = captionText.Length == 0 ? null : new ImportedParagraphPreview
            {
                Text = captionText,
                Runs = captionRuns,
                Formatting = resolver.Paragraph(element, firstText?.Ancestors(W + "r").FirstOrDefault()),
                BeforeImage = firstText is not null && drawing is not null && XNode.DocumentOrderComparer.Compare(firstText, drawing) < 0
            },
            Image = new DocumentImage
            {
                DataBase64 = Convert.ToBase64String(bytes),
                ContentType = mime,
                AltText = (string?)element.Descendants().FirstOrDefault(item => item.Name.LocalName == "docPr")?.Attribute("descr") ?? "",
                WidthMm = decimal.Round(width / 36000, 4),
                HeightMm = decimal.Round(height / 36000, 4)
            }
        };
    }
}
