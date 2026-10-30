// Проверяет повторный импорт собственных DOCX, таблицы, подписи и профили стиля.
using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Infrastructure.Documents;
using Xunit;

namespace DiplomaGit.UnitTests.Infrastructure.Documents;

public sealed class NativeDocxReimportTests
{
    private readonly OfficeImoDocumentContentCodec codec = new();

    [Fact]
    public void SelectedStyleIsEmbeddedInNativeImportAndKeepsItsObjects()
    {
        var imported = codec.Import(codec.Write(Content()).Value).Value;
        var baseline = DocumentStyleDefinition.Gost7322017();
        var style = baseline with
        {
            BlockStyles = baseline.BlockStyles with
            {
                Styles = baseline.BlockStyles.Styles.Select(block => block with
                {
                    Paragraph = block.Paragraph with { FontFamily = "Arial", FontSizePt = 16 }
                }).ToArray()
            }
        };

        var result = codec.ApplyImportedStyle(imported, style);

        Assert.False(result.IsError);
        Assert.True(result.Value.IsNative);
        var reopened = codec.Import(result.Value.Content).Value;
        Assert.Equal(JsonSerializer.Serialize(style), JsonSerializer.Serialize(reopened.Definition));
        AssertObjects(codec.Read(reopened.Content).Value);
    }

    [Fact]
    public void ExportImportAndSecondSaveRetainTableCaptionImageAndExactProfile()
    {
        var baseline = DocumentStyleDefinition.Gost7322017();
        var profile = baseline with
        {
            BlockStyles = baseline.BlockStyles with
            {
                Styles = baseline.BlockStyles.Styles.Select(style => style.Kind != SemanticBlockKind.Heading1 ? style
                    : style with
                    {
                        Paragraph = style.Paragraph with
                        {
                            FontFamily = "Arial",
                            FontSizePt = 18
                        }
                    }).ToArray()
            }
        };
        var exported = codec.Write(Content(), profile);
        Assert.False(exported.IsError);

        var imported = codec.Import(exported.Value);
        Assert.False(imported.IsError);
        Assert.True(imported.Value.IsNative);
        Assert.Equal(JsonSerializer.Serialize(profile), JsonSerializer.Serialize(imported.Value.Definition));
        var opened = codec.Read(imported.Value.Content).Value;
        Assert.Null(opened.ImportedStyle);
        Assert.Empty(opened.ImportWarnings);
        AssertObjects(opened);

        var changed = opened with
        {
            Blocks = opened.Blocks.Select(block => block.Table is null ? block
            : block with
            {
                Table = block.Table with
                {
                    Rows = [["Изменено", "B1"], ["A2", "B2"]]
                }
            }).ToArray()
        };
        var saved = codec.Write(changed, imported.Value.Definition);
        Assert.False(saved.IsError);
        var reimported = codec.Import(saved.Value);
        Assert.True(reimported.Value.IsNative);
        var reopened = codec.Read(reimported.Value.Content).Value;
        Assert.Equal("Изменено", reopened.Blocks.Single(block => block.Table is not null).Table!.Rows[0][0]);
        AssertObjects(reopened);
        Assert.Equal(TextAlignment.Center, reimported.Value.Definition.BlockStyles.Get(SemanticBlockKind.FigureCaption).Paragraph.Alignment);
    }

    [Fact]
    public void LegacyExportWithoutProfileStillRestoresCaptionedTable()
    {
        var bytes = codec.Write(Content()).Value;
        using var stream = new MemoryStream();
        stream.Write(bytes);
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, true))
        {
            XDocument document;
            using (var source = zip.GetEntry("word/document.xml")!.Open())
                document = XDocument.Load(source);
            document.Root!.Attributes().Where(attribute => attribute.Name.NamespaceName == "urn:diplomagit:style-profile:v1").Remove();
            zip.GetEntry("word/document.xml")!.Delete();
            ExternalDocxFixture.Add(zip, "word/document.xml", document.ToString());
        }
        var imported = codec.Import(stream.ToArray());
        Assert.False(imported.IsError);
        Assert.True(imported.Value.IsNative);
        AssertObjects(codec.Read(imported.Value.Content).Value);
        DocumentDefinitionValidator.Validate(imported.Value.Definition);
    }

    [Fact]
    public void ExternalFileExtractsDistinctBodyAndHeadingSettings()
    {
        var imported = codec.Import(ExternalDocxFixture.Create());
        Assert.False(imported.IsError);
        Assert.False(imported.Value.IsNative);
        var profile = imported.Value.Definition;
        DocumentDefinitionValidator.Validate(profile);
        Assert.Equal("Times New Roman", profile.BlockStyles.Get(SemanticBlockKind.Body).Paragraph.FontFamily);
        Assert.Equal(13.5m, profile.BlockStyles.Get(SemanticBlockKind.Body).Paragraph.FontSizePt);
        Assert.False(profile.BlockStyles.Get(SemanticBlockKind.Body).Paragraph.Bold);
        Assert.True(profile.BlockStyles.Get(SemanticBlockKind.Heading5).Paragraph.Bold);
    }

    [Fact]
    public void ForeignObjectAddedToExportUsesPreservingImportWithoutFlatteningItsTable()
    {
        var bytes = codec.Write(Content()).Value;
        using var stream = new MemoryStream();
        stream.Write(bytes);
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, true))
        {
            XDocument document;
            using (var source = zip.GetEntry("word/document.xml")!.Open())
                document = XDocument.Load(source);
            XNamespace word = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
            document.Root!.Element(word + "body")!.AddFirst(new XElement(word + "sdt", new XElement(word + "sdtContent",
                new XElement(word + "p", new XElement(word + "r", new XElement(word + "t", "Сторонний объект"))))));
            zip.GetEntry("word/document.xml")!.Delete();
            ExternalDocxFixture.Add(zip, "word/document.xml", document.ToString());
        }
        var imported = codec.Import(stream.ToArray());
        Assert.False(imported.IsError);
        Assert.False(imported.Value.IsNative);
        var content = codec.Read(imported.Value.Content).Value;
        AssertObjects(content);
        Assert.Contains(content.Blocks, block => block.IsReadOnly && block.Text == "Сторонний объект");
        Assert.False(codec.UpdateImported(imported.Value.Content, content).IsError);
    }

    private static void AssertObjects(DocumentContent content)
    {
        var table = content.Blocks.Single(block => block.Type == DocumentBlockType.Table);
        Assert.Equal(2, table.Table!.Rows.Count);
        Assert.All(table.Table.Rows, row => Assert.Equal(2, row.Count));
        Assert.Equal("Подпись таблицы", table.Caption);
        var image = content.Blocks.Single(block => block.Type == DocumentBlockType.Image);
        Assert.NotNull(image.Image);
        Assert.Equal("Подпись рисунка", image.Caption);
    }

    private static DocumentContent Content() => new()
    {
        Blocks = [
            new DocumentBlock { Type = DocumentBlockType.Heading1, Text = "Глава" },
            new DocumentBlock { Type = DocumentBlockType.Paragraph, Text = "Текст" },
            new DocumentBlock { Type = DocumentBlockType.Table, Text = "", Caption = "Подпись таблицы",
                Table = new DocumentTable { HeaderRow = true, Rows = [["A1", "B1"], ["A2", "B2"]] } },
            new DocumentBlock { Type = DocumentBlockType.Image, Text = "", Caption = "Подпись рисунка",
                Image = new DocumentImage { DataBase64 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aOioAAAAASUVORK5CYII=",
                    ContentType = "image/png", AltText = "Проверка", WidthMm = 30, HeightMm = 30 } }
        ]
    };
}
