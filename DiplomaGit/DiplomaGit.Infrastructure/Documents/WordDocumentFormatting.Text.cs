// Читает и записывает текст и оформление, отделяя служебные разрывы от исходного содержимого.
using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    private static IEnumerable<XElement> TextNodes(string text)
    {
        var pieces = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        for (var index = 0; index < pieces.Length; index++)
        {
            if (index > 0) yield return new XElement(W + "br");
            var tabs = pieces[index].Split('\t');
            for (var tab = 0; tab < tabs.Length; tab++)
            {
                if (tab > 0) yield return new XElement(W + "tab");
                yield return new XElement(W + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), tabs[tab]);
            }
        }
    }

    private static string ReadText(XElement element) => string.Concat(element.DescendantsAndSelf()
        .Where(child => child.Attribute(Pagination + "generated") is null)
        .Where(item => item.Name == W + "t" || item.Name == W + "tab" || item.Name == W + "br")
        .Select(item => item.Name == W + "tab" ? "\t" : item.Name == W + "br" ? "\n" : item.Value));

    private static bool IsSafeHyperlink(string link) => link.Length <= 2048 &&
        (System.Text.RegularExpressions.Regex.IsMatch(link, "^#[A-Za-z_][A-Za-z0-9_]{0,39}$")
            || Uri.TryCreate(link, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "mailto");
}
