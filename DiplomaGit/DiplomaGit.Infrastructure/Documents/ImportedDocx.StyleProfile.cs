// Восстанавливает переиспользуемые стили блоков по оформлению импортированного DOCX.
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class ImportedDocx
{
    private static ParagraphStyleDefinition? MostCommonParagraph(IEnumerable<DocumentBlock> blocks)
    {
        var mostCommonGroup = blocks
            .Where(block => block.Formatting is not null)
            .GroupBy(block => JsonSerializer.Serialize(block.Formatting))
            .OrderByDescending(group => group.Count())
            .FirstOrDefault();

        return mostCommonGroup?.First().Formatting;
    }

    private static SemanticBlockKind KindForProfile(DocumentBlock block)
    {
        if (block.Type == DocumentBlockType.Heading1 && block.Text.Trim().ToUpperInvariant()
            is "ВВЕДЕНИЕ" or "ЗАКЛЮЧЕНИЕ" or "СОДЕРЖАНИЕ" or "СПИСОК ИСПОЛЬЗОВАННЫХ ИСТОЧНИКОВ")
            return SemanticBlockKind.StructuralHeading;
        if (block.Type == DocumentBlockType.Paragraph)
        {
            if (Regex.IsMatch(block.Text, @"^\s*(Рисунок|Рис\.|Figure|Fig\.)\s*\d", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                return SemanticBlockKind.FigureCaption;
            if (Regex.IsMatch(block.Text, @"^\s*(Таблица|Table)\s*\d", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                return SemanticBlockKind.TableCaption;
        }
        return block.Type switch
        {
            DocumentBlockType.Paragraph => SemanticBlockKind.Body,
            DocumentBlockType.Image => SemanticBlockKind.Figure,
            _ when Enum.TryParse<SemanticBlockKind>(block.Type.ToString(), out var kind) => kind,
            _ => SemanticBlockKind.Body
        };
    }

    private static SemanticBlockStyleDefinition[] InferSemanticStyles(
        ImportedDocxPackage package,
        ImportedDocxStyles resolver,
        IReadOnlyCollection<DocumentBlock> blocks,
        DocumentStyleDefinition baseline,
        ParagraphStyleDefinition body)
    {
        var definitions = package.ReadRelated("styles")?.Root?.Elements(W + "style").ToArray() ?? [];
        var paragraphs = package.Body.Descendants(W + "p").ToArray();
        var observed = blocks
            .GroupBy(KindForProfile)
            .ToDictionary(group => group.Key, group => MostCommonParagraph(group));
        var templates = baseline.BlockStyles.Styles.ToList();

        foreach (var kind in observed.Keys.Where(kind => kind.ToString().StartsWith("Heading", StringComparison.Ordinal)))
        {
            if (templates.All(style => style.Kind != kind))
            {
                templates.Add(baseline.BlockStyles.Get(SemanticBlockKind.Heading4) with
                {
                    Kind = kind
                });
            }
        }

        var result = new List<SemanticBlockStyleDefinition>();
        foreach (var style in templates)
        {
            var id = GetNativeStyleId(style.Kind);
            var nativeParagraph = paragraphs.FirstOrDefault(paragraph =>
                (string?)paragraph.Element(W + "pPr")?.Element(W + "pStyle")?.Attribute(W + "val") == id);
            var candidate = observed.GetValueOrDefault(style.Kind);

            if (candidate is null && nativeParagraph is not null)
            {
                var firstTextRun = nativeParagraph.Descendants(W + "r")
                    .FirstOrDefault(run => ReadText(run).Length > 0);
                candidate = resolver.Paragraph(nativeParagraph, firstTextRun);
            }

            if (candidate is null && style.Kind == SemanticBlockKind.FigureCaption)
            {
                candidate = blocks
                    .Select(block => block.ImportedImageCaption?.Formatting)
                    .FirstOrDefault(format => format is not null);
            }

            if (candidate is null && style.Kind.ToString().StartsWith("Heading", StringComparison.Ordinal)
                && int.TryParse(style.Kind.ToString()[7..], out var level))
            {
                candidate = FindDefinedHeadingStyle(definitions, resolver, level);
            }

            if (style.Kind == SemanticBlockKind.Body)
            {
                candidate ??= body;
            }

            if (style.Kind is SemanticBlockKind.TableCell or SemanticBlockKind.TableHeader)
            {
                candidate ??= blocks.Where(block => block.Table?.CellFormatting is not null)
                    .SelectMany(block => block.Table!.CellFormatting!)
                    .SelectMany(row => row)
                    .FirstOrDefault();
            }

            result.Add(style with
            {
                Paragraph = candidate ?? style.Paragraph
            });
        }

        return result.ToArray();
    }

    private static string GetNativeStyleId(SemanticBlockKind kind)
    {
        return kind switch
        {
            SemanticBlockKind.Body => "DiplomaGitParagraph",
            SemanticBlockKind.Figure => "DiplomaGitImage",
            _ when kind.ToString().StartsWith("Heading", StringComparison.Ordinal) => kind.ToString(),
            _ => "DiplomaGit" + kind
        };
    }

    private static ParagraphStyleDefinition? FindDefinedHeadingStyle(
        IEnumerable<XElement> definitions,
        ImportedDocxStyles resolver,
        int level)
    {
        foreach (var definition in definitions)
        {
            var styleId = (string?)definition.Attribute(W + "styleId") ?? "";
            var paragraph = CreateParagraphWithStyle(styleId);
            if (resolver.HeadingLevel(paragraph) == level)
            {
                return resolver.Paragraph(paragraph);
            }
        }

        return null;
    }

    private static XElement CreateParagraphWithStyle(string styleId)
    {
        var styleReference = new XElement(W + "pStyle", new XAttribute(W + "val", styleId));
        var properties = new XElement(W + "pPr", styleReference);

        return new XElement(W + "p", properties);
    }
}
