using System.Xml.Linq;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    private static IEnumerable<XElement> Field(string instruction)
    {
        yield return CreateFieldMarker("begin");
        yield return CreateFieldInstruction(instruction, preserveSpace: true);
        yield return CreateFieldMarker("end");
    }

    private static XElement CreateFieldMarker(string marker)
    {
        return new XElement(W + "r",
            new XElement(W + "fldChar", new XAttribute(W + "fldCharType", marker)));
    }

    private static XElement CreateFieldInstruction(string instruction, bool preserveSpace = false)
    {
        var text = new XElement(W + "instrText", instruction);
        if (preserveSpace)
            text.Add(new XAttribute(XNamespace.Xml + "space", "preserve"));

        return new XElement(W + "r", text);
    }

    private static void SetDelayedPageNumber(XElement paragraph, PageNumberingDefinition settings)
    {
        if (!settings.Enabled || settings.FirstNumberedPage == 1 || !ContainsPageNumberField(paragraph))
            return;

        var prefix = RemoveFieldQuotes(settings.Prefix);
        var suffix = RemoveFieldQuotes(settings.Suffix);
        var numberFormat = PageNumberFieldFormat(settings.Format);
        var numberCalculation = $" - {settings.FirstNumberedPage} + {settings.StartAt} \\* {numberFormat} ";

        paragraph.Elements().Where(element => element.Name != W + "pPr").Remove();
        paragraph.Add(
            CreateFieldMarker("begin"),
            CreateFieldInstruction(" IF "),
            Field(" PAGE \\* Arabic "),
            CreateFieldInstruction($" >= {settings.FirstNumberedPage} \"{prefix}"),
            CreateFieldMarker("begin"),
            CreateFieldInstruction(" = "),
            Field(" PAGE \\* Arabic "),
            CreateFieldInstruction(numberCalculation),
            CreateFieldMarker("end"),
            CreateFieldInstruction($"{suffix}\" \"\" "),
            CreateFieldMarker("separate"),
            CreateFieldMarker("end"));
    }

    private static bool ContainsPageNumberField(XElement paragraph)
    {
        var hasComplexField = paragraph.Descendants(W + "instrText")
            .Any(instruction => instruction.Value.Trim().StartsWith("PAGE", StringComparison.Ordinal));

        var hasSimpleField = paragraph.Descendants(W + "fldSimple")
            .Any(field => ((string?)field.Attribute(W + "instr"))?.Trim()
                .StartsWith("PAGE", StringComparison.Ordinal) == true);

        return hasComplexField || hasSimpleField;
    }

    private static string RemoveFieldQuotes(string text) => text.Replace("\"", "", StringComparison.Ordinal);

    private static string PageNumberFieldFormat(PageNumberFormat format) => format switch
    {
        PageNumberFormat.UpperRoman => "ROMAN",
        PageNumberFormat.LowerRoman => "roman",
        PageNumberFormat.UpperLetter => "ALPHABETIC",
        PageNumberFormat.LowerLetter => "alphabetic",
        _ => "Arabic"
    };
}
