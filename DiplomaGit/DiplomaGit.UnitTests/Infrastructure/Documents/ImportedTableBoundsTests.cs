using System.IO.Compression;
using System.Xml.Linq;
using DiplomaGit.Infrastructure.Documents;
using Xunit;
namespace DiplomaGit.UnitTests.Infrastructure.Documents;
public class ImportedTableBoundsTests
{
    [Fact]
    public void ImportScalesTableGridAndCellsToPrintableWidth()
    {
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        using var stream = new MemoryStream();
        stream.Write(ExternalDocxFixture.Create());
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, true))
        {
            XDocument document;
            using (var part = zip.GetEntry("word/document.xml")!.Open()) document = XDocument.Load(part);
            var table = document.Descendants(w + "tbl").First();
            var properties = table.Element(w + "tblPr")!;
            properties.Element(w + "tblW")?.Remove();
            properties.AddFirst(new XElement(w + "tblW", new XAttribute(w + "w", 20000), new XAttribute(w + "type", "dxa")));
            foreach (var column in table.Descendants(w + "gridCol")) column.SetAttributeValue(w + "w", 10000);
            zip.GetEntry("word/document.xml")!.Delete();
            using var output = zip.CreateEntry("word/document.xml").Open();
            document.Save(output);
        }
        var codec = new OfficeImoDocumentContentCodec();
        var imported = codec.Import(stream.ToArray());
        Assert.False(imported.IsError);
        using var saved = new ZipArchive(new MemoryStream(imported.Value.Content));
        using var xml = saved.GetEntry("word/document.xml")!.Open();
        var restored = XDocument.Load(xml);
        var section = restored.Descendants(w + "sectPr").Last();
        double Number(XElement element, string attribute) => double.Parse(element.Attribute(w + attribute)!.Value, System.Globalization.CultureInfo.InvariantCulture);
        var width = Number(section.Element(w + "pgSz")!, "w") - Number(section.Element(w + "pgMar")!, "left") - Number(section.Element(w + "pgMar")!, "right");
        var result = restored.Descendants(w + "tbl").First();
        Assert.True(Number(result.Element(w + "tblPr")!.Element(w + "tblW")!, "w") <= width);
        Assert.True(result.Element(w + "tblGrid")!.Elements(w + "gridCol").Sum(column => Number(column, "w")) <= width);
    }
}
