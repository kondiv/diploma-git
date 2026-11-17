using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Contracts.Documents.Responses;

namespace DiplomaGit.Application.Documents;

/// <summary>Изображения передаются один раз; лёгкая проекция не является содержимым для сохранения.</summary>
public static partial class DocumentEditorTransport
{
    public static DocumentEditorResponse Optimize(DocumentEditorResponse response, IReadOnlyCollection<string>? knownAssets = null, string? knownViewId = null)
    {
        var known = new HashSet<string>(knownAssets ?? [], StringComparer.Ordinal);
        var assets = new Dictionary<string, EditorImageAsset>(StringComparer.Ordinal);
        var html = ImageDataUri().Replace(response.Html, match =>
        {
            var data = match.Groups[2].Value;
            var contentType = match.Groups[1].Value;
            var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(contentType + ":" + data))).ToLowerInvariant();
            if (!known.Contains(id)) assets.TryAdd(id, new EditorImageAsset(contentType, data));
            return "data-editor-asset='" + id + "'";
        });
        var content = response.Document.Content;
        var optimized = response with
        {
            Html = html, Assets = assets,
            Document = response.Document with
            {
                Content = content with
                {
                    ImportedStyle = null,
                    Blocks = content.Blocks.Select(block => block with
                    {
                        Formatting = null, Runs = null, ImportedContents = null, ImportedImageCaption = null,
                        Image = WithoutData(block.Image), Table = WithoutTableData(block.Table)
                    }).ToArray()
                }
            }
        };
        return WithFragments(optimized, knownViewId);
    }

    private sealed record CachedView(string ViewId, IReadOnlyDictionary<string, string> Fragments, long Weight, DateTime UsedUtc);
    private static readonly object ViewsLock = new();
    private static readonly Dictionary<Guid, CachedView> Views = [];
    private const long MaximumViewCharacters = 8L * 1024 * 1024;
    private static long viewCharacters;

    private static DocumentEditorResponse WithFragments(DocumentEditorResponse response, string? knownViewId)
    {
        var matches = Fragments().Matches(response.Html);
        var canvas = CanvasStyle().Match(response.Html);
        if (matches.Count == 0 || !canvas.Success) return response;
        var order = matches.Select(match => match.Groups[1].Value).ToArray();
        var current = matches.ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value, StringComparer.Ordinal);
        var viewId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(response.Html))).ToLowerInvariant();
        var weight = current.Sum(item => (long)item.Key.Length + item.Value.Length);
        IReadOnlyDictionary<string, string> changed = current;
        lock (ViewsLock)
        {
            var documentId = response.Document.Id;
            if (Views.TryGetValue(documentId, out var previous) && previous.ViewId == knownViewId)
                changed = current.Where(item => !previous.Fragments.TryGetValue(item.Key, out var html) || html != item.Value)
                    .ToDictionary(item => item.Key, item => item.Value, StringComparer.Ordinal);
            if (weight <= MaximumViewCharacters)
            {
                if (Views.Remove(documentId, out var old)) viewCharacters -= old.Weight;
                while (Views.Count >= 8 || viewCharacters + weight > MaximumViewCharacters)
                {
                    var oldest = Views.MinBy(item => item.Value.UsedUtc);
                    Views.Remove(oldest.Key);
                    viewCharacters -= oldest.Value.Weight;
                }
                Views[documentId] = new CachedView(viewId, current, weight, DateTime.UtcNow);
                viewCharacters += weight;
            }
        }
        return response with
        {
            Html = "", ViewId = viewId, CanvasStyle = canvas.Groups[1].Value,
            FragmentOrder = order, Fragments = changed
        };
    }

    [GeneratedRegex("<!--editor-fragment:([^>]+)-->(.*?)<!--/editor-fragment-->", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Fragments();

    [GeneratedRegex("^<div class='server-document' style='([^']+)'>", RegexOptions.CultureInvariant)]
    private static partial Regex CanvasStyle();

    private static DocumentImage? WithoutData(DocumentImage? image) => image is null ? null : image with { DataBase64 = "" };
    private static DocumentTable? WithoutTableData(DocumentTable? table) => table is null ? null : table with
    {
        CellFormatting = null,
        CellContents = table.CellContents?.Select(row => (IReadOnlyList<DocumentTableCellContent>)row.Select(cell => cell with
        {
            NestedTable = WithoutTableData(cell.NestedTable),
            Images = cell.Images.Select(image => WithoutData(image)!).ToArray()
        }).ToArray()).ToArray()
    };

    [GeneratedRegex("src='data:([a-zA-Z0-9.+/-]+);base64,([^']+)'", RegexOptions.CultureInvariant)]
    private static partial Regex ImageDataUri();
}
