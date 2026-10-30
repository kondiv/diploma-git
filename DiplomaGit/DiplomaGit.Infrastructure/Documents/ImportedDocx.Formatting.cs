// Применяет выбранный профиль к тексту и страницам импорта, сохраняя исходные объекты DOCX.
using System.Xml.Linq;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class ImportedDocx
{
    internal static byte[] ApplyStyle(byte[] original, DocumentStyleDefinition style, byte[] template)
    {
        using var package = new ImportedDocxPackage(original);
        using var layoutPackage = new ImportedDocxPackage(template);
        var resolver = new ImportedDocxStyles(package.ReadRelated("styles"), package.ReadRelated("theme"));
        var relationships = package.DocumentRelationships();
        var numbering = package.ReadRelated("numbering");

        foreach (var paragraph in package.Body.Descendants(W + "p").ToArray())
        {
            var block = ReadParagraph(paragraph, resolver, relationships, numbering);
            var kind = paragraph.Ancestors(W + "tc").Any()
                ? SemanticBlockKind.TableCell
                : KindForProfile(block);
            var blockStyle = style.BlockStyles.Styles.FirstOrDefault(item => item.Kind == kind)
                ?? WordDocumentFormatting.GetBlockStyle(style, block.Type);
            var paragraphStyle = blockStyle.Paragraph;
            var runs = paragraph.Descendants(W + "r").ToArray();
            var boldRuns = runs.ToDictionary(run => run, run => resolver.Paragraph(paragraph, run).Bold);

            WordDocumentFormatting.ApplyImportedParagraph(paragraph, paragraphStyle);
            foreach (var run in runs)
            {
                var runStyle = paragraphStyle with { Bold = paragraphStyle.Bold || boldRuns[run] };
                WordDocumentFormatting.RestyleImportedRun(run, runStyle);
            }
        }

        var layout = layoutPackage.Body.Element(W + "sectPr")!;
        // Ссылки на колонтитулы, нумерацию и границы секций принадлежат исходному пакету.
        var pageProperties = new[] { "pgSz", "pgMar", "cols", "vAlign" };
        foreach (var section in package.Document.Descendants(W + "sectPr").ToArray())
        {
            foreach (var property in pageProperties)
            {
                section.Elements(W + property).Remove();
                if (layout.Element(W + property) is { } value)
                {
                    section.Add(new XElement(value));
                }
            }

            WordDocumentFormatting.NormalizeImportedProperties(section);
        }

        return package.Save();
    }
}
