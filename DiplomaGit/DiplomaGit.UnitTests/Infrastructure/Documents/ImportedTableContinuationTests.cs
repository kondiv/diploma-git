using System.IO.Compression;
using System.Xml.Linq;
using DiplomaGit.Infrastructure.Documents;
using Xunit;

namespace DiplomaGit.UnitTests.Infrastructure.Documents;

public sealed class ImportedTableContinuationTests
{
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private readonly OfficeImoDocumentContentCodec codec = new();

    [Theory]
    [InlineData("1.1", false)]
    [InlineData("1.2", false)] // A typo in the source continuation must not introduce another break.
    [InlineData("1.1", true)]
    public void ExplicitContinuationBecomesOneTableAndRetainsFormattedRows(string number, bool repeatedHeader)
    {
        var source = Source(number, repeatedHeader: repeatedHeader);
        var imported = codec.Import(source);
        Assert.False(imported.IsError);
        var content = codec.Read(imported.Value.Content).Value;
        var table = Assert.Single(content.Blocks, block => block.Table is not null);
        Assert.Equal("Шапка|Первая часть|Вторая часть", string.Join('|', table.Table!.Rows.Select(row => row[0])));
        Assert.DoesNotContain(content.Blocks, block => block.Type == DiplomaGit.Application.Contracts.Documents.Models.DocumentBlockType.PageBreak);
        Assert.DoesNotContain(content.Blocks, block => block.Text.StartsWith("Продолжение", StringComparison.Ordinal));

        var updated = codec.UpdateImported(imported.Value.Content, content);
        Assert.False(updated.IsError);
        Assert.Equal(3, Assert.Single(codec.Read(updated.Value).Value.Blocks, block => block.Table is not null).Table!.Rows.Count);
        using var stream = new MemoryStream(updated.Value);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        using var part = zip.GetEntry("word/document.xml")!.Open();
        var xml = XDocument.Load(part);
        var secondPart = xml.Descendants(W + "r").Single(run => run.Element(W + "t")?.Value == "Вторая часть");
        Assert.NotNull(secondPart.Element(W + "rPr")?.Element(W + "i"));
    }

    [Theory]
    [InlineData("text")]
    [InlineData("section")]
    [InlineData("bookmark")]
    [InlineData("grid")]
    [InlineData("no-label")]
    public void IndependentTablesAndProtectedBoundariesArePreserved(string boundary)
    {
        var imported = codec.Import(Source("1.1", boundary));
        Assert.False(imported.IsError);
        Assert.Equal(2, codec.Read(imported.Value.Content).Value.Blocks.Count(block => block.Table is not null));
    }

    private static byte[] Source(string number, string? boundary = null, bool repeatedHeader = false)
    {
        using var stream = new MemoryStream();
        stream.Write(ExternalDocxFixture.Create());
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, true))
        {
            var entry = zip.GetEntry("word/document.xml")!;
            XDocument document;
            using (var part = entry.Open()) document = XDocument.Load(part);
            var body = document.Root!.Element(W + "body")!;
            var section = body.Element(W + "sectPr");
            section?.Remove();
            var header = Row("Шапка");
            header.AddFirst(new XElement(W + "trPr", new XElement(W + "tblHeader")));
            var tail = Table(Row("Вторая часть", italic: true));
            if (repeatedHeader) tail.Elements(W + "tr").First().AddBeforeSelf(new XElement(header));
            if (boundary == "grid") tail.Element(W + "tblGrid")!.Add(new XElement(W + "gridCol", new XAttribute(W + "w", "1")));
            XElement? barrier = boundary switch
            {
                "text" => Paragraph("Пояснение между таблицами"),
                "section" => new XElement(W + "p", new XElement(W + "pPr", new XElement(W + "sectPr"))),
                "bookmark" => new XElement(W + "p", new XElement(W + "bookmarkStart", new XAttribute(W + "id", "42"), new XAttribute(W + "name", "keep"))),
                _ => null
            };
            body.ReplaceNodes(
                Paragraph("Таблица 1.1 – Проверка"), Table(header, Row("Первая часть")),
                Paragraph(""), new XElement(W + "p", new XElement(W + "r", new XElement(W + "br", new XAttribute(W + "type", "page")))),
                barrier, Paragraph(boundary == "no-label" ? "Новая таблица" : "Продолжение Таблицы " + number), tail, section);
            entry.Delete();
            using var output = zip.CreateEntry("word/document.xml").Open();
            document.Save(output);
        }
        return stream.ToArray();
    }

    private static XElement Paragraph(string text) => new(W + "p", new XElement(W + "r", new XElement(W + "t", text)));

    private static XElement Row(string text, bool italic = false) => new(W + "tr",
        new XElement(W + "tc", new XElement(W + "tcPr", new XElement(W + "tcW", new XAttribute(W + "w", "4000"), new XAttribute(W + "type", "dxa"))),
            new XElement(W + "p", new XElement(W + "r", italic ? new XElement(W + "rPr", new XElement(W + "i")) : null, new XElement(W + "t", text)))));

    private static XElement Table(params XElement[] rows) => new(W + "tbl",
        new XElement(W + "tblPr", new XElement(W + "tblW", new XAttribute(W + "w", "4000"), new XAttribute(W + "type", "dxa"))),
        new XElement(W + "tblGrid", new XElement(W + "gridCol", new XAttribute(W + "w", "4000"))), rows);
}
