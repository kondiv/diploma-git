using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace DiplomaGit.Infrastructure.Documents;

/// <summary>Rejoins explicitly labelled, manually split tables before editor pagination.</summary>
internal static class ImportedTableContinuations
{
    private static readonly XNamespace W = ImportedDocxPackage.Word;
    private static readonly Regex Caption = new(@"^\s*(?:Таблица|Table)\s+\d", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex Continuation = new(@"^\s*(?:Продолжение\s+таблицы|Continuation\s+of\s+Table)\s+[\p{L}\d]+(?:\.[\p{L}\d]+)*\s*\.?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static void Restore(XDocument document)
    {
        var body = document.Root?.Element(W + "body");
        if (body is null) return;
        foreach (var table in body.Elements(W + "tbl").ToArray())
        {
            if (table.Parent is null || table.ElementsBeforeSelf().LastOrDefault() is not { } title
                || title.Name != W + "p" || !Caption.IsMatch(Text(title))) continue;

            while (true)
            {
                var separators = new List<XElement>();
                var next = table.ElementsAfterSelf().FirstOrDefault();
                while (next is not null && IsSeparator(next))
                {
                    separators.Add(next);
                    next = next.ElementsAfterSelf().FirstOrDefault();
                }
                if (next is null || !IsPlainParagraph(next) || !Continuation.IsMatch(Text(next))) break;
                var continuation = next;
                next = next.ElementsAfterSelf().FirstOrDefault();
                while (next is not null && IsSeparator(next))
                {
                    separators.Add(next);
                    next = next.ElementsAfterSelf().FirstOrDefault();
                }
                // A continuation label can contain a source numbering typo. Adjacency and
                // compatible column grids identify the table; its original title owns the number.
                if (next?.Name != W + "tbl" || !CompatibleGrid(table, next)) break;

                var rows = next.Elements(W + "tr").ToArray();
                var first = table.Elements(W + "tr").FirstOrDefault();
                if (first?.Element(W + "trPr")?.Element(W + "tblHeader") is not null
                    && rows.FirstOrDefault() is { } repeated
                    && first.Elements(W + "tc").Select(Text).SequenceEqual(repeated.Elements(W + "tc").Select(Text)))
                    rows = rows.Skip(1).ToArray();
                if (rows.Length == 0) break;
                table.Add(rows.Select(row => new XElement(row)));
                foreach (var separator in separators) separator.Remove();
                continuation.Remove();
                next.Remove();
            }
        }
    }

    private static bool CompatibleGrid(XElement first, XElement second)
    {
        var left = first.Element(W + "tblGrid")?.Elements(W + "gridCol").ToArray();
        var right = second.Element(W + "tblGrid")?.Elements(W + "gridCol").ToArray();
        if (left is null || right is null || left.Length == 0 || left.Length != right.Length) return false;
        static decimal Width(XElement column) => decimal.TryParse((string?)column.Attribute(W + "w"),
            NumberStyles.Number, CultureInfo.InvariantCulture, out var width) ? width : 0;
        return left.Sum(Width) > 0 && Math.Abs(left.Sum(Width) - right.Sum(Width)) <= 2;
    }

    private static bool IsPlainParagraph(XElement element) => element.Name == W + "p"
        && !element.Descendants().Any(node => node.Name == W + "sectPr" || node.Name == W + "drawing"
            || node.Name == W + "pict" || node.Name == W + "fldChar" || node.Name == W + "instrText"
            || node.Name == W + "bookmarkStart" || node.Name == W + "bookmarkEnd"
            || node.Name == W + "commentRangeStart" || node.Name == W + "commentRangeEnd"
            || node.Name == W + "commentReference" || node.Name == W + "footnoteReference"
            || node.Name == W + "endnoteReference" || node.Name == W + "sym" || node.Name == W + "object"
            || node.Name == W + "sdt" || node.Name == W + "fldSimple"
            || node.Name == W + "ins" || node.Name == W + "del");

    private static bool IsSeparator(XElement element) => IsPlainParagraph(element)
        && string.IsNullOrWhiteSpace(Text(element));

    private static string Text(XElement element) => string.Concat(element.Descendants(W + "t").Select(node => node.Value));
}
