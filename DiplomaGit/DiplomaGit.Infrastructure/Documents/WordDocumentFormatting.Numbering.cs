// Формирует стили нумерации списков и маркеры заголовков для DOCX и серверного измерения.
using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    internal static string? LayoutHeadingNumber(DocumentBlock block, DocumentStyleDefinition style, int[] counters)
    {
        var paragraph = new XElement(W + "p", new XElement(W + "pPr"));
        var definition = GetBlockStyle(style, block.Type);
        WriteHeadingNumber(block, paragraph.Element(W + "pPr")!, definition.Paragraph, style.Rules.HeadingNumbering, counters);
        var text = ReadParagraphText(paragraph);
        return text.Length > 0 ? text : null;
    }

    private static void AddNumbering(XElement numbering, int id, ListLayoutDefinition list, int start,
        ParagraphStyleDefinition paragraphStyle, string separator = ".", string suffix = "space",
        IReadOnlyList<ParagraphStyleDefinition>? levelStyles = null)
    {
        var definition = new XElement(W + "abstractNum", new XAttribute(W + "abstractNumId", id),
            new XElement(W + "multiLevelType", new XAttribute(W + "val", "multilevel")));
        
        for (var index = 0; index < 9; index++)
        {
            var numberTemplate = list.IncludeParentNumbers
                ? string.Join(separator, Enumerable.Range(1, index + 1).Select(level => "%" + level))
                : "%" + (index + 1);
            var marker = list.Marker.Replace("%1", numberTemplate, StringComparison.Ordinal);
            var runProperties = new XElement(W + "rPr");
            
            ApplyRun(runProperties, levelStyles is null ? paragraphStyle : levelStyles[Math.Min(index, levelStyles.Count - 1)]);
            definition.Add(new XElement(W + "lvl", new XAttribute(W + "ilvl", index),
                new XElement(W + "start", new XAttribute(W + "val", start)),
                new XElement(W + "numFmt", new XAttribute(W + "val", list.NumberFormat switch
                {
                    ListNumberFormat.Arabic => "decimal", ListNumberFormat.LowerRussianLetter => "russianLower",
                    ListNumberFormat.UpperRussianLetter => "russianUpper", _ => ToCamelCase(list.NumberFormat)
                })),
                
                new XElement(W + "lvlRestart", new XAttribute(W + "val", list.RestartAfterHigherLevel ? index : 0)),
                new XElement(W + "suff", new XAttribute(W + "val", suffix)),
                new XElement(W + "lvlText", new XAttribute(W + "val", marker)),
                new XElement(W + "lvlJc", new XAttribute(W + "val", "left")),
                new XElement(W + "pPr", new XElement(W + "ind",
                    new XAttribute(W + "left", MillimetersToTwips(list.LeftIndentMm + index * list.LevelIndentStepMm)),
                    new XAttribute(W + "hanging", MillimetersToTwips(list.HangingIndentMm)))), runProperties));
        }
        
        var firstInstance = numbering.Element(W + "num");
        if (firstInstance is null) numbering.Add(definition); else firstInstance.AddBeforeSelf(definition);
        numbering.Add(new XElement(W + "num", new XAttribute(W + "numId", id),
            new XElement(W + "abstractNumId", new XAttribute(W + "val", id))));
    }

    private static void WriteHeadingNumber(DocumentBlock block, XElement properties,
        ParagraphStyleDefinition paragraphStyle, HeadingNumberingRulesDefinition rules, int[] headingCounters)
    {
        var headingLevel = HeadingLevel(block.Type);
        var structuralHeading = block.Type == DocumentBlockType.Heading1 && block.Text.Trim().ToUpperInvariant()
            is "ВВЕДЕНИЕ" or "ЗАКЛЮЧЕНИЕ" or "СОДЕРЖАНИЕ" or "СПИСОК ИСПОЛЬЗОВАННЫХ ИСТОЧНИКОВ" or "СПИСОК ИСТОЧНИКОВ";
        
        if (headingLevel >= 0 && !structuralHeading)
        {
            headingCounters[headingLevel]++;
            Array.Clear(headingCounters, headingLevel + 1, headingCounters.Length - headingLevel - 1);
        }
        
        if (rules.Enabled && headingLevel >= 0 && !structuralHeading
            && headingLevel < rules.MaximumDepth
            && headingCounters.Take(headingLevel + 1).All(counter => counter > 0))
        {
            var number = string.Join(rules.Separator, headingCounters.Take(headingLevel + 1))
                + (rules.TrailingPeriod ? "." : string.Empty)
                + rules.NumberSuffix;
            var numberProperties = new XElement(W + "rPr");
            ApplyRun(numberProperties, paragraphStyle);
            Set(numberProperties, "rStyle", HeadingNumberStyle);
            properties.AddAfterSelf(new XElement(W + "r", numberProperties, TextNodes(number)));
        }
    }

    private static void WriteListProperties(XElement properties, ListLayoutDefinition list,
        int level, int id, decimal rightIndentMm)
    {
        properties.Element(W + "numPr")?.Remove();
        properties.Element(W + "ind")?.Remove();
        properties.Add(new XElement(W + "ind",
            new XAttribute(W + "left", MillimetersToTwips(list.LeftIndentMm + (level - 1) * list.LevelIndentStepMm)),
            new XAttribute(W + "right", MillimetersToTwips(rightIndentMm)),
            new XAttribute(W + "hanging", MillimetersToTwips(list.HangingIndentMm))));
        
        properties.Add(new XElement(W + "numPr",
            new XElement(W + "ilvl", new XAttribute(W + "val", level - 1)),
            new XElement(W + "numId", new XAttribute(W + "val", id))));
    }
}
