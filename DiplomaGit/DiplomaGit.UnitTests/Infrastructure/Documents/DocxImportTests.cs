// Проверяет чтение сторонних DOCX, сохранение оформления и отклонение неверных файлов.
using System.IO.Compression;
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Infrastructure.Documents;
using Xunit;

namespace DiplomaGit.UnitTests.Infrastructure.Documents;

public sealed class DocxImportTests
{
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private readonly OfficeImoDocumentContentCodec codec = new();


    [Fact]
    public void ExternalTableEditInvalidatesContinuationSnapshotInsteadOfOverwritingTheEdit()
    {
        var style = DocumentStyleDefinition.Gost7322017();
        style = style with { Layout = style.Layout with { Page = style.Layout.Page with { HeightMm = 110 } } };
        var written = codec.Write(new DocumentContent { Blocks = [new DocumentBlock
        {
            Type = DocumentBlockType.Table, Text = "", Caption = "Проверка", CaptionPrefix = "Таблица 1",
            Table = new DocumentTable { Rows = Enumerable.Range(1, 30)
                .Select(index => (IReadOnlyList<string>)new[] { "Данные " + index, "Ячейка" }).ToArray() }
        }] }, style);
        Assert.False(written.IsError);
        var changed = RewritePart(written.Value, "word/document.xml", xml =>
            xml.Descendants(W + "tc").First().Descendants(W + "t").First().Value = "Внешняя правка");
        var imported = codec.Import(changed);
        Assert.False(imported.IsError);
        Assert.False(imported.Value.IsNative);
        Assert.Contains("Внешняя правка", string.Concat(codec.Read(imported.Value.Content).Value.Blocks.Select(block => block.Text)));
    }

    [Fact]
    public void ImportedDocumentAcceptsImageAndRetainsOneMediaCopyAfterTextSave()
    {
        var imported = codec.Import(ExternalDocxFixture.Create()).Value;
        var content = DiplomaGit.Application.Documents.DocumentBlockIdentity.Ensure(codec.Read(imported.Content).Value);
        var image = new DocumentBlock
        {
            BlockId = Guid.CreateVersion7(), Type = DocumentBlockType.Image, Text = "", Caption = "Новый рисунок",
            Image = new DocumentImage
            {
                ContentType = "image/png", WidthMm = 25, HeightMm = 25, AltText = "Описание",
                DataBase64 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aOioAAAAASUVORK5CYII="
            }
        };
        var saved = codec.UpdateImported(imported.Content, content with { Blocks = content.Blocks.Append(image).ToArray() });
        Assert.False(saved.IsError);
        var reopened = codec.Read(saved.Value).Value;
        var actual = Assert.Single(reopened.Blocks, block => block.BlockId == image.BlockId);
        Assert.False(actual.IsReadOnly);
        Assert.Equal(image.Image, actual.Image);
        Assert.Equal(image.Caption, actual.Caption);
        var savedAgain = codec.UpdateImported(saved.Value, reopened);
        Assert.False(savedAgain.IsError);
        using var stream = new MemoryStream(savedAgain.Value);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        Assert.Single(archive.Entries, entry => entry.FullName.StartsWith("word/media/dg", StringComparison.Ordinal));
        var removed = codec.UpdateImported(savedAgain.Value, reopened with
        {
            Blocks = reopened.Blocks.Where(block => block.BlockId != image.BlockId).ToArray()
        });
        Assert.False(removed.IsError);
        Assert.DoesNotContain(codec.Read(removed.Value).Value.Blocks, block => block.BlockId == image.BlockId);
    }

    [Fact]
    public void ContentsEntriesAreNotChainedTogetherAndStructuralLabelsRetainTheirSemanticType()
    {
        var source = RewritePart(ExternalDocxFixture.Create(), "word/document.xml", xml =>
        {
            var body = xml.Root!.Element(W + "body")!;
            var section = body.Element(W + "sectPr");
            body.ReplaceNodes(
                new XElement(W + "p", new XElement(W + "pPr", new XElement(W + "jc", new XAttribute(W + "val", "center"))),
                    new XElement(W + "r", new XElement(W + "t", "ОГЛАВЛЕНИЕ"))),
                new XElement(W + "sdt",
                    new XElement(W + "sdtPr", new XElement(W + "docPartObj", new XElement(W + "docPartGallery", new XAttribute(W + "val", "Table of Contents")))),
                    new XElement(W + "sdtContent", Enumerable.Range(1, 6).Select(index =>
                        new XElement(W + "p", new XElement(W + "r", new XElement(W + "t", "Раздел " + index)))))), section);
        });
        var imported = codec.Import(source);
        Assert.False(imported.IsError);
        var read = codec.Read(imported.Value.Content).Value;
        Assert.Equal(DocumentBlockType.StructuralHeading, read.Blocks.First().Type);
        var entries = Part(imported.Value.Content, "word/document.xml").Descendants(W + "sdtContent").Elements(W + "p");
        Assert.All(entries, paragraph => Assert.Equal("0", (string?)paragraph.Element(W + "pPr")?.Element(W + "keepNext")?.Attribute(W + "val")));
    }

    [Fact]
    public void EmptyImportedParagraphAfterEnterKeepsFontForTheNextTypedText()
    {
        var source = RewritePart(ExternalDocxFixture.Create(), "word/document.xml", xml =>
        {
            foreach (var run in xml.Descendants(W + "r"))
            {
                run.Element(W + "rPr")?.Remove();
                run.AddFirst(new XElement(W + "rPr", new XElement(W + "sz", new XAttribute(W + "val", 32)),
                    new XElement(W + "rFonts", new XAttribute(W + "ascii", "Courier New"), new XAttribute(W + "hAnsi", "Courier New"))));
            }
        });
        var imported = codec.Import(source).Value;
        var content = DiplomaGit.Application.Documents.DocumentBlockIdentity.Ensure(codec.Read(imported.Content).Value);
        var paragraph = content.Blocks.First(block => block.Type == DocumentBlockType.Paragraph && !block.IsReadOnly);
        var command = new DiplomaGit.Application.Contracts.Documents.Requests.EditDocumentRequest
        {
            Action = "Split", ExpectedCommitSha = "test", BlockId = paragraph.BlockId,
            Start = paragraph.Text.Length, End = paragraph.Text.Length
        };
        var split = DiplomaGit.Application.Documents.DocumentEditEngine.Apply(content, command).Value;
        var saved = codec.UpdateImported(imported.Content, split.Content);
        Assert.False(saved.IsError);
        var reopened = codec.Read(saved.Value).Value;
        var empty = reopened.Blocks.First(block => block.BlockId == split.FocusBlockId);
        Assert.Equal(16, empty.Formatting!.FontSizePt);
        Assert.Equal("Courier New", empty.Formatting.FontFamily);
        var typed = DiplomaGit.Application.Documents.DocumentEditEngine.Apply(reopened, command with
        {
            Action = "ReplaceText", BlockId = empty.BlockId, Start = 0, End = 0, Text = "Новый текст"
        }).Value;
        var next = codec.UpdateImported(saved.Value, typed.Content);
        Assert.False(next.IsError);
        var result = codec.Read(next.Value).Value.Blocks.First(block => block.BlockId == empty.BlockId);
        Assert.Equal(16, result.Formatting!.FontSizePt);
        Assert.Equal("Courier New", result.Formatting.FontFamily);
    }

    [Fact]
    public void EnterInImportedParagraphPreservesIdentityAndAllowsFurtherTypingAfterReopen()
    {
        var imported = codec.Import(ExternalDocxFixture.Create()).Value;
        var content = DiplomaGit.Application.Documents.DocumentBlockIdentity.Ensure(codec.Read(imported.Content).Value);
        var paragraph = content.Blocks.First(block => block.Type == DocumentBlockType.Paragraph && !block.IsReadOnly);
        var command = new DiplomaGit.Application.Contracts.Documents.Requests.EditDocumentRequest
        {
            Action = "Split", ExpectedCommitSha = "test", BlockId = paragraph.BlockId,
            Start = paragraph.Text.Length, End = paragraph.Text.Length
        };
        var split = DiplomaGit.Application.Documents.DocumentEditEngine.Apply(content, command);
        Assert.False(split.IsError);
        var saved = codec.UpdateImported(imported.Content, split.Value.Content);
        Assert.False(saved.IsError);
        var reopened = codec.Read(saved.Value).Value;
        Assert.Contains(reopened.Blocks, block => block.BlockId == split.Value.FocusBlockId);
        var typed = DiplomaGit.Application.Documents.DocumentEditEngine.Apply(reopened, command with
        {
            Action = "ReplaceText", BlockId = split.Value.FocusBlockId, Start = 0, End = 0, Text = "Новая строка"
        });
        Assert.False(typed.IsError);
        var savedAgain = codec.UpdateImported(saved.Value, typed.Value.Content);
        Assert.False(savedAgain.IsError);
        Assert.Contains(codec.Read(savedAgain.Value).Value.Blocks,
            block => block.BlockId == split.Value.FocusBlockId && block.Text == "Новая строка");
    }

    [Theory]
    [InlineData(TextAlignment.Left)]
    [InlineData(TextAlignment.Center)]
    [InlineData(TextAlignment.Right)]
    [InlineData(TextAlignment.Justify)]
    public void ManualAlignmentInImportedDocumentClearsRedLineAndSideIndents(TextAlignment alignment)
    {
        var imported = codec.Import(ExternalDocxFixture.Create()).Value;
        var content = codec.Read(imported.Content).Value;
        var target = content.Blocks.First(block => block.Type == DocumentBlockType.Paragraph && !block.IsReadOnly);
        var saved = codec.UpdateImported(imported.Content, content with
        {
            Blocks = content.Blocks.Select(block => block == target ? block with { Alignment = alignment } : block).ToArray()
        });
        Assert.False(saved.IsError);
        var paragraph = codec.Read(saved.Value).Value.Blocks.First(block => block.SourceId == target.SourceId);
        Assert.Equal(alignment, paragraph.Formatting!.Alignment);
        Assert.Equal(0, paragraph.Formatting.FirstLineIndentMm);
        Assert.Equal(0, paragraph.Formatting.LeftIndentMm);
        Assert.Equal(0, paragraph.Formatting.RightIndentMm);
    }

    [Fact]
    public void SelectedStyleChangesExternalTextAndPageWithoutRemovingTables()
    {
        var source = RewritePart(ExternalDocxFixture.Create(), "word/document.xml", document =>
            document.Descendants(W + "p").First().Elements(W + "r").First()
                .AddFirst(new XElement(W + "rPr", new XElement(W + "b"))));
        var imported = codec.Import(source).Value;
        var before = codec.Read(imported.Content).Value;
        var style = DocumentStyleDefinition.Gost7322017();

        var result = codec.ApplyImportedStyle(imported, style);

        Assert.False(result.IsError);
        Assert.False(result.Value.IsNative);
        var after = codec.Read(result.Value.Content).Value;
        Assert.Equal(before.Blocks.Select(block => block.Text), after.Blocks.Select(block => block.Text));
        Assert.Equal(before.Blocks.Count(block => block.Table is not null), after.Blocks.Count(block => block.Table is not null));
        var paragraph = after.Blocks.First(block => block.Type == DocumentBlockType.Paragraph);
        var bodyStyle = style.BlockStyles.Get(SemanticBlockKind.Body).Paragraph;
        Assert.Equal(bodyStyle.FontFamily, paragraph.Formatting!.FontFamily);
        Assert.Equal(bodyStyle.FontSizePt, paragraph.Formatting.FontSizePt);
        Assert.Equal(bodyStyle.FirstLineIndentMm, paragraph.Formatting.FirstLineIndentMm, 1);
        Assert.True(paragraph.Runs!.First().Formatting!.Bold);
        Assert.Equal(210m, after.ImportedStyle!.Layout.Page.WidthMm!.Value, 1);
        Assert.Equal(297m, after.ImportedStyle.Layout.Page.HeightMm!.Value, 1);

        var saved = codec.UpdateImported(result.Value.Content, after);
        Assert.False(saved.IsError);
        Assert.Equal(after.Blocks.Select(block => block.Text), codec.Read(saved.Value).Value.Blocks.Select(block => block.Text));
    }

    [Fact]
    public void SelectedStyleDoesNotDuplicateExistingPageBreakBeforeHeading()
    {
        var source = RewritePart(ExternalDocxFixture.Create(), "word/document.xml", document =>
        {
            var body = document.Root!.Element(W + "body")!;
            var section = body.Element(W + "sectPr")!;
            section.AddBeforeSelf(
                new XElement(W + "p",
                    new XElement(W + "pPr", new XElement(W + "pStyle", new XAttribute(W + "val", "Heading1"))),
                    new XElement(W + "r", new XElement(W + "br", new XAttribute(W + "type", "page")))),
                new XElement(W + "p",
                    new XElement(W + "pPr", new XElement(W + "pStyle", new XAttribute(W + "val", "Heading1"))),
                    new XElement(W + "r", new XElement(W + "t", "ВВЕДЕНИЕ"))),
                new XElement(W + "p",
                    new XElement(W + "pPr", new XElement(W + "pStyle", new XAttribute(W + "val", "Heading1"))),
                    new XElement(W + "r", new XElement(W + "t", "СЛЕДУЮЩАЯ ГЛАВА"))));
        });
        var imported = codec.Import(source).Value;

        var result = codec.ApplyImportedStyle(imported, DocumentStyleDefinition.Gost7322017());

        Assert.False(result.IsError);
        var paragraphs = Part(result.Value.Content, "word/document.xml").Root!.Element(W + "body")!
            .Elements(W + "p").TakeLast(3).ToArray();
        Assert.Equal("0", (string?)paragraphs[0].Element(W + "pPr")!.Element(W + "pageBreakBefore")?.Attribute(W + "val"));
        Assert.Equal("0", (string?)paragraphs[1].Element(W + "pPr")!.Element(W + "pageBreakBefore")?.Attribute(W + "val"));
        Assert.Equal("1", (string?)paragraphs[2].Element(W + "pPr")!.Element(W + "pageBreakBefore")?.Attribute(W + "val"));
        Assert.NotNull(paragraphs[0].Descendants(W + "br")
            .SingleOrDefault(element => (string?)element.Attribute(W + "type") == "page"));
    }

    [Fact]
    public void SelectedStylePreservesNestedListIndentInSavedDocx()
    {
        var source = RewritePart(ExternalDocxFixture.Create(), "word/document.xml", document =>
        {
            var item = document.Descendants(W + "p").Single(p => p.Element(W + "pPr")?.Element(W + "numPr") is not null);
            var nested = new XElement(item);
            nested.Descendants(W + "ilvl").Single().SetAttributeValue(W + "val", 1);
            item.AddAfterSelf(nested);
        });
        var imported = codec.Import(source).Value;
        var result = codec.ApplyImportedStyle(imported, DocumentStyleDefinition.Gost7322017());
        Assert.False(result.IsError);
        var items = Part(result.Value.Content, "word/document.xml").Descendants(W + "p")
            .Where(p => p.Element(W + "pPr")?.Element(W + "numPr") is not null).ToArray();
        var first = decimal.Parse(items[0].Element(W + "pPr")!.Element(W + "ind")!.Attribute(W + "start")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        var second = decimal.Parse(items[1].Element(W + "pPr")!.Element(W + "ind")!.Attribute(W + "start")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(second > first);
        Assert.NotNull(items[1].Element(W + "pPr")!.Element(W + "ind")!.Attribute(W + "hanging"));
    }

    [Fact]
    public void ListingCaptionStaysWithFollowingCodeTableWithoutRewritingItsStyle()
    {
        var source = RewritePart(ExternalDocxFixture.Create(), "word/document.xml", document =>
        {
            var table = document.Descendants(W + "tbl").First();
            table.AddBeforeSelf(new XElement(W + "p", new XElement(W + "pPr",
                new XElement(W + "keepNext", new XAttribute(W + "val", "0"))),
                new XElement(W + "r", new XElement(W + "rPr", new XElement(W + "i")),
                    new XElement(W + "t", "Листинг 4.5 - Редактирование данных на фронтенде"))));
        });
        var imported = codec.Import(source).Value.Content;
        var projection = codec.Read(imported).Value;
        var caption = projection.Blocks.Single(block => block.Text.StartsWith("Листинг 4.5", StringComparison.Ordinal));
        var saved = codec.UpdateImported(imported, projection);

        Assert.True(caption.KeepWithNextBlock);
        Assert.False(caption.Formatting!.KeepWithNext);
        Assert.True(caption.Runs!.First().Formatting!.Italic);
        Assert.False(saved.IsError);
        var before = Part(imported, "word/document.xml").Descendants(W + "tbl").First();
        var after = Part(saved.Value, "word/document.xml").Descendants(W + "tbl").First();
        Assert.True(XNode.DeepEquals(before, after));
        Assert.True(XNode.DeepEquals(before.PreviousNode, after.PreviousNode));
    }

    [Fact]
    public void TableCaptionStaysWithFollowingImportedTable()
    {
        var source = RewritePart(ExternalDocxFixture.Create(), "word/document.xml", document =>
        {
            var table = document.Descendants(W + "tbl").First();
            table.AddBeforeSelf(new XElement(W + "p",
                new XElement(W + "r", new XElement(W + "t", "Таблица 2.1 - Результаты"))));
        });

        var imported = codec.Import(source).Value.Content;
        var projection = codec.Read(imported).Value;

        var caption = projection.Blocks.Single(block => block.Text.StartsWith("Таблица 2.1", StringComparison.Ordinal));
        Assert.True(caption.KeepWithNextBlock);
        Assert.Equal(DocumentBlockType.Table, projection.Blocks.ElementAt(
            projection.Blocks.ToList().IndexOf(caption) + 1).Type);
    }

    [Fact]
    public void TrailingPageBreakRetainsParagraphFontsAndMovesFollowingContent()
    {
        var source = RewritePart(ExternalDocxFixture.Create(), "word/document.xml", document =>
            document.Descendants(W + "p").First().Add(new XElement(W + "r",
                new XElement(W + "br", new XAttribute(W + "type", "page")))));
        var imported = codec.Import(source).Value.Content;
        var projection = codec.Read(imported).Value;
        var paragraph = projection.Blocks.First();
        var saved = codec.UpdateImported(imported, projection);

        Assert.True(paragraph.PageBreakAfter);
        Assert.True(paragraph.IsReadOnly);
        Assert.Equal("Текст код", paragraph.Text);
        Assert.Equal("Times New Roman", paragraph.Formatting!.FontFamily);
        Assert.Equal(13.5m, paragraph.Formatting.FontSizePt);
        Assert.Equal(12.7m, paragraph.Formatting.FirstLineIndentMm);
        Assert.Equal("Consolas", paragraph.Runs!.Last().Formatting!.FontFamily);
        Assert.False(saved.IsError);
        Assert.True(XNode.DeepEquals(Part(imported, "word/document.xml").Descendants(W + "p").First(),
            Part(saved.Value, "word/document.xml").Descendants(W + "p").First()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ImageCaptionIsPreservedInsideOrAfterTheImageParagraph(bool inlineCaption)
    {
        var source = RewritePart(ExternalDocxFixture.Create(), "word/document.xml", document =>
        {
            var image = XElement.Parse("""
                <w:p xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"
                     xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"
                     xmlns:wp="http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing"
                     xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main">
                  <w:pPr><w:jc w:val="center"/></w:pPr>
                  <w:r><w:drawing><wp:inline><wp:extent cx="3600001" cy="5400001"/>
                    <a:graphic><a:graphicData><a:blip r:embed="picture"/></a:graphicData></a:graphic>
                  </wp:inline></w:drawing></w:r>
                </w:p>
                """);
            var caption = XElement.Parse("""
                <w:p xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
                  <w:pPr><w:jc w:val="center"/></w:pPr>
                  <w:r><w:rPr><w:rFonts w:ascii="Times New Roman"/><w:b/><w:sz w:val="24"/></w:rPr>
                  <w:t>Рисунок 2.1 - Проверка подписи</w:t></w:r>
                </w:p>
                """);
            if (inlineCaption)
                image.Add(new XElement(W + "r", new XElement(W + "br")), caption.Elements(W + "r"));
            document.Root!.Element(W + "body")!.AddFirst(inlineCaption ? [image] : new[] { image, caption });
        });
        source = RewritePart(source, "word/_rels/document.xml.rels", document =>
            document.Root!.Add(new XElement(document.Root.Name.Namespace + "Relationship",
                new XAttribute("Id", "picture"), new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/image"),
                new XAttribute("Target", "media/picture.png"))));
        using var stream = new MemoryStream();
        stream.Write(source);
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Update, true))
        {
            using var media = archive.CreateEntry("word/media/picture.png").Open();
            media.Write(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aOioAAAAASUVORK5CYII="));
        }
        var imported = codec.Import(stream.ToArray()).Value.Content;
        var projection = codec.Read(imported).Value;
        var block = projection.Blocks.First();
        var browserBlocks = projection.Blocks.Select(item => item.Image is null ? item : item with
        {
            Image = item.Image with { WidthMm = (decimal)(double)(3600001m / 36000m), HeightMm = (decimal)(double)(5400001m / 36000m) }
        }).ToArray();
        var saved = codec.UpdateImported(imported, projection with { Blocks = browserBlocks });

        Assert.Equal(DocumentBlockType.Image, block.Type);
        Assert.Equal(100m, block.Image!.WidthMm);
        Assert.Equal(150m, block.Image.HeightMm);
        if (inlineCaption)
        {
            Assert.Equal("Рисунок 2.1 - Проверка подписи", block.ImportedImageCaption!.Text);
            Assert.Equal(12m, block.ImportedImageCaption.Formatting.FontSizePt);
            Assert.True(block.ImportedImageCaption.Runs.First().Bold);
        }
        else
        {
            Assert.True(block.KeepWithNextBlock);
            Assert.Equal("Рисунок 2.1 - Проверка подписи", projection.Blocks.ElementAt(1).Text);
        }
        Assert.False(saved.IsError);
        Assert.True(XNode.DeepEquals(Part(imported, "word/document.xml").Descendants(W + "p").First(),
            Part(saved.Value, "word/document.xml").Descendants(W + "p").First()));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(708.6614173228347, 12.5)]
    public void DirectFirstLineIndentReplacesInheritedHangingIndent(double twips, double millimeters)
    {
        var source = RewritePart(ExternalDocxFixture.Create(), "word/styles.xml", document =>
        {
            var style = document.Root!.Elements(W + "style").Single(item => (string?)item.Attribute(W + "styleId") == "Base");
            style.Add(new XElement(W + "pPr", new XElement(W + "ind", new XAttribute(W + "hanging", "566.9291338582675"))));
        });
        source = RewritePart(source, "word/document.xml", document =>
        {
            var paragraph = document.Descendants(W + "p").ElementAt(1);
            paragraph.Element(W + "pPr")!.Add(new XElement(W + "ind", new XAttribute(W + "firstLine", twips)));
        });

        var imported = codec.Import(source);
        var content = codec.Read(imported.Value.Content).Value;
        var heading = content.Blocks.ElementAt(1);

        Assert.Equal((decimal)millimeters, heading.Formatting!.FirstLineIndentMm);
    }

    [Fact]
    public void CachedContentsKeepRowsFormattingLinksAndPageNumbersAndRoundTripUnchanged()
    {
        var source = RewritePart(ExternalDocxFixture.Create(), "word/document.xml", document =>
        {
            document.Root!.Element(W + "body")!.AddFirst(XElement.Parse("""
                <w:sdt xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
                  <w:sdtPr><w:docPartObj><w:docPartGallery w:val="Table of Contents"/></w:docPartObj></w:sdtPr>
                  <w:sdtContent>
                    <w:p><w:pPr><w:tabs><w:tab w:val="right" w:leader="dot" w:pos="8640"/></w:tabs></w:pPr>
                      <w:hyperlink w:anchor="_intro"><w:r><w:t>ВВЕДЕНИЕ</w:t><w:tab/></w:r></w:hyperlink><w:r><w:t>4</w:t></w:r></w:p>
                    <w:p><w:pPr><w:ind w:left="720"/></w:pPr><w:r><w:t>1. Теория</w:t><w:tab/><w:t>6</w:t></w:r></w:p>
                  </w:sdtContent>
                </w:sdt>
                """));
        });

        var imported = codec.Import(source).Value.Content;
        var content = codec.Read(imported).Value;
        var contents = content.Blocks.First();
        var saved = codec.UpdateImported(imported, content);

        Assert.Equal(DocumentBlockType.TableOfContents, contents.Type);
        Assert.True(contents.IsReadOnly);
        var entries = contents.ImportedContents!.ToArray();
        Assert.Equal(2, entries.Length);
        Assert.Equal("ВВЕДЕНИЕ", entries[0].Text);
        Assert.Equal("4", entries[0].PageNumber);
        Assert.Equal("#_intro", entries[0].Runs.First().Link);
        Assert.Equal(152.4m, entries[0].TabPositionMm);
        Assert.True(entries[0].DottedLeader);
        Assert.Equal(12.7m, entries[1].Formatting.LeftIndentMm);
        Assert.False(saved.IsError);
        var importedContents = Part(imported, "word/document.xml").Descendants(W + "sdt").First();
        Assert.Contains(importedContents.Descendants(W + "tab"),
            tab => (string?)tab.Attribute(W + "val") == "right");
        Assert.True(XNode.DeepEquals(importedContents,
            Part(saved.Value, "word/document.xml").Descendants(W + "sdt").First()));
    }

    [Fact]
    public void StandalonePageBreakIsProjectedAsBreakAndOriginalXmlIsPreserved()
    {
        var source = RewritePart(ExternalDocxFixture.Create(), "word/document.xml", document =>
            document.Root!.Element(W + "body")!.AddFirst(new XElement(W + "p",
                new XElement(W + "r", new XElement(W + "br", new XAttribute(W + "type", "page"))))));
        var imported = codec.Import(source).Value.Content;
        var content = codec.Read(imported).Value;
        var saved = codec.UpdateImported(imported, content);

        Assert.Equal(DocumentBlockType.PageBreak, content.Blocks.First().Type);
        Assert.True(content.Blocks.First().IsReadOnly);
        Assert.False(saved.IsError);
        Assert.True(XNode.DeepEquals(Part(imported, "word/document.xml").Descendants(W + "p").First(),
            Part(saved.Value, "word/document.xml").Descendants(W + "p").First()));
    }

    private static byte[] RewritePart(byte[] source, string path, Action<XDocument> change)
    {
        using var stream = new MemoryStream();
        stream.Write(source);
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, true))
        {
            var document = Part(source, path);
            change(document);
            zip.GetEntry(path)!.Delete();
            ExternalDocxFixture.Add(zip, path, document.ToString());
        }
        return stream.ToArray();
    }

    [Fact]
    public void ExternalStylesResolveInheritanceAndDirectRunOverridesWithoutGost()
    {
        // Arrange
        var bytes = ExternalDocxFixture.Create();

        // Act
        var imported = codec.Import(bytes);
        var read = codec.Read(imported.Value.Content);
        var blocks = read.Value.Blocks.ToArray();

        // Assert
        Assert.False(imported.IsError);
        Assert.False(read.IsError);
        Assert.Equal("Текст код", blocks[0].Text);
        var paragraph = blocks[0].Formatting!;
        Assert.Equal("Times New Roman", paragraph.FontFamily);
        Assert.Equal(13.5m, paragraph.FontSizePt);
        Assert.Equal(TextAlignment.Center, paragraph.Alignment);
        Assert.Equal(LineSpacingMode.Exact, paragraph.LineSpacing.Mode);
        Assert.Equal(16m, paragraph.LineSpacing.Value);
        Assert.Equal(12.7m, paragraph.FirstLineIndentMm);
        Assert.Equal(10.00125m, paragraph.LeftIndentMm);
        var code = blocks[0].Runs!.Last();
        Assert.Equal("Consolas", code.Formatting!.FontFamily);
        Assert.Equal(10m, code.Formatting.FontSizePt);
        Assert.True(code.Formatting.Italic);
        Assert.Equal("#AB1234", code.Formatting.Color);
        Assert.Equal(DocumentBlockType.Heading5, blocks[1].Type);
        Assert.Equal("3)", blocks[2].DisplayNumber);
        Assert.Equal("Ячейка", blocks[3].Table!.Rows[0][0]);
        Assert.True(blocks[4].IsReadOnly);
        Assert.NotEmpty(read.Value.ImportWarnings);
        Assert.Equal(215.9m, read.Value.ImportedStyle!.Layout.Page.WidthMm);
        Assert.Equal(279.4m, read.Value.ImportedStyle.Layout.Page.HeightMm);
        Assert.All(blocks, block => Assert.NotNull(block.SourceId));
    }

    [Fact]
    public void TextEditRetainsOriginalStylesHeadersSectionsAndOtherPackageParts()
    {
        // Arrange
        var bytes = ExternalDocxFixture.Create();
        var imported = codec.Import(bytes).Value.Content;
        var projection = codec.Read(imported).Value;
        var blocks = projection.Blocks.ToArray();
        var first = blocks[0];
        blocks[0] = first with
        {
            Text = "Новый текст код",
            Runs = first.Runs!.Select((run, index) => index == 0 ? run with { Text = "Новый текст " } : run).ToArray()
        };
        var originalXml = Part(bytes, "word/document.xml");

        // Act
        var saved = codec.UpdateImported(imported, projection with
        {
            Blocks = blocks
        });
        var reopened = codec.Read(saved.Value);
        var savedXml = Part(saved.Value, "word/document.xml");

        // Assert
        Assert.False(saved.IsError);
        Assert.Equal("Новый текст код", reopened.Value.Blocks.First().Text);
        Assert.True(XNode.DeepEquals(originalXml.Descendants(W + "pPr").First(), savedXml.Descendants(W + "pPr").First()));
        Assert.True(XNode.DeepEquals(originalXml.Descendants(W + "sectPr").Single(), savedXml.Descendants(W + "sectPr").Single()));
        Assert.True(XNode.DeepEquals(Part(imported, "word/document.xml").Descendants(W + "tbl").Single(), savedXml.Descendants(W + "tbl").Single()));
        foreach (var name in new[] { "word/styles.xml", "word/header1.xml", "word/numbering.xml", "[Content_Types].xml" })
            Assert.Equal(PartBytes(bytes, name), PartBytes(saved.Value, name));
        Assert.Equal("Consolas", reopened.Value.Blocks.First().Runs!.Last().Formatting!.FontFamily);
    }

    [Fact]
    public void NewParagraphCopiesExactOriginalParagraphPropertiesAndCharacterStyle()
    {
        // Arrange
        var original = codec.Import(ExternalDocxFixture.Create()).Value.Content;
        var content = codec.Read(original).Value;
        var first = content.Blocks.First();
        var added = first with
        {
            SourceId = null,
            FormattingSourceId = first.SourceId
        };

        // Act
        var saved = codec.UpdateImported(original, content with
        {
            Blocks = content.Blocks.Append(added).ToArray()
        });
        var read = codec.Read(saved.Value).Value;
        var paragraphs = Part(saved.Value, "word/document.xml").Root!.Element(W + "body")!.Elements(W + "p").ToArray();

        // Assert
        Assert.False(saved.IsError);
        Assert.Equal(first.Text, read.Blocks.Last().Text);
        Assert.Equal(16m, read.Blocks.Last().Formatting!.LineSpacing.Value);
        Assert.True(XNode.DeepEquals(paragraphs[0].Element(W + "pPr"), paragraphs[^1].Element(W + "pPr")));
        Assert.Equal("Consolas", read.Blocks.Last().Runs!.Last().Formatting!.FontFamily);
    }

    [Fact]
    public void ComplexObjectsCannotBeSilentlyChangedOrRemoved()
    {
        // Arrange
        var original = codec.Import(ExternalDocxFixture.Create()).Value.Content;
        var content = codec.Read(original).Value;
        var blocks = content.Blocks.ToArray();
        var changed = content with
        {
            Blocks = blocks.Select(block => block.IsReadOnly ? block with { Text = "Подмена" } : block).ToArray()
        };
        var removed = content with
        {
            Blocks = blocks.Where(block => !block.IsReadOnly).ToArray()
        };

        // Act
        var changeResult = codec.UpdateImported(original, changed);
        var removeResult = codec.UpdateImported(original, removed);

        // Assert
        Assert.True(changeResult.IsError);
        Assert.True(removeResult.IsError);
        Assert.Equal("Documents.UnsupportedImportedEdit", changeResult.FirstError.Code);
    }

    [Fact]
    public void InvalidPackagesAndMacrosAreRejected()
    {
        // Arrange
        using var stream = new MemoryStream();
        stream.Write(ExternalDocxFixture.Create());
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, true))
            ExternalDocxFixture.Add(zip, "word/vbaProject.bin", "macro");

        // Act
        var malformed = codec.Import([1, 2, 3]);
        var macros = codec.Import(stream.ToArray());

        // Assert
        Assert.True(malformed.IsError);
        Assert.True(macros.IsError);
        Assert.Equal("Documents.InvalidImport", malformed.FirstError.Code);
    }

    [Fact]
    public void StrictDocxUsesTheSameProjectionAndRetainsItsOriginalDialect()
    {
        // Arrange
        const string transitional = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        const string strict = "http://purl.oclc.org/ooxml/wordprocessingml/main";
        using var stream = new MemoryStream();
        stream.Write(ExternalDocxFixture.Create());
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, true))
        {
            foreach (var entry in zip.Entries.Where(entry => entry.FullName.EndsWith(".xml", StringComparison.Ordinal)).ToArray())
            {
                string text;
                using (var reader = new StreamReader(entry.Open()))
                    text = reader.ReadToEnd();
                var path = entry.FullName;
                entry.Delete();
                ExternalDocxFixture.Add(zip, path, text.Replace(transitional, strict, StringComparison.Ordinal));
            }
        }

        // Act
        var imported = codec.Import(stream.ToArray());
        var projection = codec.Read(imported.Value.Content);
        var saved = codec.UpdateImported(imported.Value.Content, projection.Value);

        // Assert
        Assert.False(imported.IsError);
        Assert.False(saved.IsError);
        Assert.Equal("Текст код", projection.Value.Blocks.First().Text);
        Assert.Equal("Times New Roman", projection.Value.Blocks.First().Formatting!.FontFamily);
        Assert.Equal(strict, Part(saved.Value, "word/document.xml").Root!.Name.NamespaceName);
    }

    [Fact]
    public void DuplicateEntriesAndForeignBlockIdsAreRejected()
    {
        // Arrange
        var bytes = ExternalDocxFixture.Create();
        using var stream = new MemoryStream();
        stream.Write(bytes);
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, true))
            ExternalDocxFixture.Add(zip, "word/styles.xml", "<duplicate/>");
        var original = codec.Import(bytes).Value.Content;
        var projection = codec.Read(original).Value;
        var foreign = projection with
        {
            Blocks = projection.Blocks.Select((block, index) => index == 0
            ? block with
            {
                SourceId = Guid.NewGuid().ToString("N")
            } : block).ToArray()
        };

        // Act
        var duplicate = codec.Import(stream.ToArray());
        var changed = codec.UpdateImported(original, foreign);

        // Assert
        Assert.True(duplicate.IsError);
        Assert.True(changed.IsError);
    }

    [Fact]
    public void EditingImportedBoldKeepsRunPropertiesInValidOpenXmlOrder()
    {
        // Arrange
        var bytes = codec.Write(new DocumentContent { Blocks = [new DocumentBlock { Type = DocumentBlockType.Paragraph, Text = "Исходный текст" }] }).Value;
        // An external edit invalidates the native profile snapshot and uses preserving import.
        bytes = RewritePart(bytes, "word/document.xml", xml => xml.Descendants(W + "t").First().Value += " (Word)");
        var imported = codec.Import(bytes).Value.Content;
        var content = codec.Read(imported).Value;
        var first = content.Blocks.First();
        var runs = first.Runs!.Select(run => run with { Text = run.Text + " ещё", Bold = true }).ToArray();
        var updated = content with
        {
            Blocks = [first with { Text = string.Concat(runs.Select(run => run.Text)), Runs = runs }]
        };

        // Act
        var saved = codec.UpdateImported(imported, updated);
        using var stream = new MemoryStream(saved.Value);
        using var document = DocumentFormat.OpenXml.Packaging.WordprocessingDocument.Open(stream, false);
        var errors = new DocumentFormat.OpenXml.Validation.OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Office2013).Validate(document).ToArray();

        // Assert
        Assert.False(saved.IsError);
        Assert.Empty(errors);
        Assert.True(codec.Read(saved.Value).Value.Blocks.First().Runs!.First().Bold);
    }

    [Fact]
    public void EditingTableTextRetainsFormattingOfUnchangedCharacterFragments()
    {
        // Arrange
        using var source = new MemoryStream();
        source.Write(ExternalDocxFixture.Create());
        using (var zip = new ZipArchive(source, ZipArchiveMode.Update, true))
        {
            var entry = zip.GetEntry("word/document.xml")!;
            XDocument xml;
            using (var reader = entry.Open())
                xml = XDocument.Load(reader);
            var paragraph = xml.Descendants(W + "tc").Single().Element(W + "p")!;
            paragraph.ReplaceNodes(new XElement(W + "r", new XElement(W + "t", "Текст ")),
                new XElement(W + "r", new XElement(W + "rPr", new XElement(W + "rStyle", new XAttribute(W + "val", "Code"))), new XElement(W + "t", "код")));
            entry.Delete();
            ExternalDocxFixture.Add(zip, "word/document.xml", xml.ToString());
        }
        var imported = codec.Import(source.ToArray()).Value.Content;
        var projection = codec.Read(imported).Value;
        IReadOnlyList<IReadOnlyList<string>> editedRows = [["Новый текст код"]];
        var changed = projection with
        {
            Blocks = projection.Blocks.Select(block => block.Table is null ? block
            : block with
            {
                Table = block.Table with
                {
                    Rows = editedRows
                }
            }).ToArray()
        };

        // Act
        var saved = codec.UpdateImported(imported, changed);
        var xmlAfter = Part(saved.Value, "word/document.xml");
        var codeRun = xmlAfter.Descendants(W + "tc").Single().Descendants(W + "r").Last();

        // Assert
        Assert.False(saved.IsError);
        Assert.Equal("код", string.Concat(codeRun.Descendants(W + "t").Select(text => text.Value)));
        Assert.Equal("Code", (string?)codeRun.Element(W + "rPr")?.Element(W + "rStyle")?.Attribute(W + "val"));
    }

    [Fact]
    public void PackageRelationshipsDetermineLocationsInsteadOfHardcodedWordPaths()
    {
        // Arrange
        using var input = new MemoryStream(ExternalDocxFixture.Create());
        using var original = new ZipArchive(input, ZipArchiveMode.Read);
        using var output = new MemoryStream();
        using (var rewritten = new ZipArchive(output, ZipArchiveMode.Create, true))
        {
            foreach (var entry in original.Entries)
            {
                using var reader = new StreamReader(entry.Open());
                var xml = reader.ReadToEnd().Replace("word/document.xml", "custom/content.xml", StringComparison.Ordinal)
                    .Replace("/word/", "/custom/", StringComparison.Ordinal);
                var path = entry.FullName.Replace("word/_rels/document.xml.rels", "custom/_rels/content.xml.rels", StringComparison.Ordinal)
                    .Replace("word/document.xml", "custom/content.xml", StringComparison.Ordinal)
                    .Replace("word/", "custom/", StringComparison.Ordinal);
                ExternalDocxFixture.Add(rewritten, path, xml);
            }
        }

        // Act
        var imported = codec.Import(output.ToArray());
        var content = codec.Read(imported.Value.Content);
        var saved = codec.UpdateImported(imported.Value.Content, content.Value);

        // Assert
        Assert.False(imported.IsError);
        Assert.False(saved.IsError);
        Assert.Equal("Текст код", content.Value.Blocks.First().Text);
        Assert.Equal("Times New Roman", content.Value.Blocks.First().Formatting!.FontFamily);
        Assert.NotNull(Part(saved.Value, "custom/content.xml").Root);
    }

    private static byte[] PartBytes(byte[] bytes, string path)
    {
        using var stream = new MemoryStream(bytes);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        using var input = zip.GetEntry(path)!.Open();
        using var result = new MemoryStream();
        input.CopyTo(result);
        return result.ToArray();
    }

    private static XDocument Part(byte[] bytes, string path) => XDocument.Load(new MemoryStream(PartBytes(bytes, path)), LoadOptions.PreserveWhitespace);
}
