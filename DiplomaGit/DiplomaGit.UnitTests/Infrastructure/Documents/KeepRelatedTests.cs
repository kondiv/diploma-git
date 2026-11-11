using System.IO.Compression;
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Infrastructure.Documents;
using Xunit;
namespace DiplomaGit.UnitTests.Infrastructure.Documents;
public class KeepRelatedTests
{
    [Fact]
    public void ContentsAndTableCaptionHaveActualWordPaginationProperties()
    {
        var codec = new OfficeImoDocumentContentCodec();
        var result = codec.Write(new DocumentContent { Blocks = [
            new DocumentBlock { Type = DocumentBlockType.StructuralHeading, Text = "СОДЕРЖАНИЕ" },
            new DocumentBlock { Type = DocumentBlockType.TableOfContents, Text = "" },
            new DocumentBlock { Type = DocumentBlockType.Heading1, Text = "Введение" },
            new DocumentBlock { Type = DocumentBlockType.Table, Text = "", Caption = "Проверка",
                Table = new DocumentTable { Rows = [["Ячейка"]] } }
        ] });
        Assert.False(result.IsError);
        using var zip = new ZipArchive(new MemoryStream(result.Value));
        using var part = zip.GetEntry("word/document.xml")!.Open();
        var document = XDocument.Load(part);
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        var title = document.Descendants(w + "p").First();
        Assert.Equal("1", (string?)title.Element(w + "pPr")?.Element(w + "keepNext")?.Attribute(w + "val"));
        var field = document.Descendants(w + "fldSimple").First(item => ((string?)item.Attribute(w + "instr"))?.Contains("PAGEREF") == true);
        Assert.False(string.IsNullOrWhiteSpace(field.Descendants(w + "t").First().Value));
        var tableWrapper = document.Descendants(w + "sdt").First(item => item.Descendants(w + "tbl").Any());
        var caption = tableWrapper.Descendants(w + "p").First();
        Assert.Equal("1", (string?)caption.Element(w + "pPr")?.Element(w + "keepNext")?.Attribute(w + "val"));
    }
    [Fact]
    public void FigureCaptionBetweenTwoImagesBelongsToThePreviousImage()
    {
        var image = new DocumentImage { DataBase64 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aOioAAAAASUVORK5CYII=", ContentType = "image/png" };
        var codec = new OfficeImoDocumentContentCodec();
        var result = codec.Write(new DocumentContent { Blocks = [
            new DocumentBlock { Type = DocumentBlockType.Image, Text = "", Image = image },
            new DocumentBlock { Type = DocumentBlockType.Paragraph, Text = "Рисунок 2.6 — Подпись" },
            new DocumentBlock { Type = DocumentBlockType.Image, Text = "", Image = image, Caption = "Следующий рисунок" }
        ] });
        Assert.False(result.IsError);
        using var zip = new ZipArchive(new MemoryStream(result.Value));
        using var part = zip.GetEntry("word/document.xml")!.Open();
        var document = XDocument.Load(part);
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        var body = document.Root!.Element(w + "body")!.Elements().ToArray();
        Assert.Equal("1", (string?)body[0].Element(w + "pPr")?.Element(w + "keepNext")?.Attribute(w + "val"));
        Assert.NotEqual("1", (string?)body[1].Element(w + "pPr")?.Element(w + "keepNext")?.Attribute(w + "val"));
    }
    [Fact]
    public void CaptionDoesNotChainAllRowsOfLongTableTogether()
    {
        var result = new OfficeImoDocumentContentCodec().Write(new DocumentContent { Blocks = [
            new DocumentBlock { Type = DocumentBlockType.Table, Text = "", Caption = "Продолжение таблицы",
                Table = new DocumentTable { Rows = Enumerable.Range(0, 60)
                    .Select(index => (IReadOnlyList<string>)["Строка " + index]).ToArray() } }
        ] });
        Assert.False(result.IsError);
        using var zip = new ZipArchive(new MemoryStream(result.Value));
        using var part = zip.GetEntry("word/document.xml")!.Open();
        var xml = XDocument.Load(part);
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        var wrapper = xml.Descendants(w + "sdt").First(element => element.Descendants(w + "tbl").Any());
        var caption = wrapper.Descendants(w + "p").First();
        Assert.Equal("1", (string?)caption.Element(w + "pPr")?.Element(w + "keepNext")?.Attribute(w + "val"));
        var rows = wrapper.Descendants(w + "tbl").First().Elements(w + "tr").ToArray();
        Assert.All(rows, row => Assert.NotEqual("1", (string?)row.Descendants(w + "p").Last()
            .Element(w + "pPr")?.Element(w + "keepNext")?.Attribute(w + "val")));
    }

}
