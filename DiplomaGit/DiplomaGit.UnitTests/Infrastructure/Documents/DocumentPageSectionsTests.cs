using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Documents.Validation;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Infrastructure.Documents;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using Xunit;

namespace DiplomaGit.UnitTests.Infrastructure.Documents;

public sealed class DocumentPageSectionsTests
{
    private static readonly string[] Orientations = ["portrait", "landscape", "portrait"];
    [Fact]
    public void SelectedTextHasLandscapeSectionAndRestoresPortraitAcrossSaves()
    {
        var portrait = new DocumentPageSetup();
        var landscape = new DocumentPageSetup { Orientation = PageOrientation.Landscape, Size = PageSize.A3 };
        var content = new DocumentContent
        {
            Blocks =
            [
                new() { Type = DocumentBlockType.Paragraph, Text = "Разработка специализированного сайта для" },
                new() { Type = DocumentBlockType.Paragraph, Text = "поиска тиммейтов актуальна", PageSetup = landscape,
                    Runs = [new() { Text = "поиска тиммейтов актуальна", Bold = true, Link = "https://example.org" }] },
                new() { Type = DocumentBlockType.Paragraph, Text = "Повышает качество игрового опыта", PageSetup = portrait }
            ]
        };
        var codec = new OfficeImoDocumentContentCodec();
        for (var iteration = 0; iteration < 2; iteration++)
        {
            var saved = codec.Write(content);
            Assert.False(saved.IsError);
            using var stream = new MemoryStream(saved.Value);
            using var word = WordprocessingDocument.Open(stream, false);
            Assert.Empty(new OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Office2013).Validate(word));
            XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
            var xml = XElement.Parse(word.MainDocumentPart!.Document!.OuterXml);
            var sections = xml.Descendants(w + "sectPr").ToArray();
            Assert.Equal(3, sections.Length);
            Assert.Equal(Orientations, sections.Select(section => (string?)section.Element(w + "pgSz")!.Attribute(w + "orient")));
            var reopened = codec.Read(saved.Value);
            Assert.False(reopened.IsError);
            Assert.Equal(content.Blocks.Select(block => block.Text), reopened.Value.Blocks.Select(block => block.Text));
            Assert.Equal(content.Blocks.Select(block => block.PageSetup), reopened.Value.Blocks.Select(block => block.PageSetup));
            Assert.True(reopened.Value.Blocks.ElementAt(1).Runs!.Single().Bold);
            Assert.Equal("https://example.org", reopened.Value.Blocks.ElementAt(1).Runs!.Single().Link);
            var imported = codec.Import(saved.Value);
            Assert.False(imported.IsError);
            Assert.True(imported.Value.IsNative);
            content = reopened.Value;
        }
    }

    [Fact]
    public void OverflowPagesInheritSectionPaperAndFollowingSectionRestoresIt()
    {
        var content = new DocumentContent
        {
            Blocks =
            [
                new() { Type = DocumentBlockType.Paragraph, Text = "Начало" },
                new() { Type = DocumentBlockType.Paragraph,
                    Text = string.Join('\n', Enumerable.Repeat("Альбомная страница", 120)),
                    PageSetup = new() { Orientation = PageOrientation.Landscape } },
                new() { Type = DocumentBlockType.Paragraph, Text = "Продолжение", PageSetup = new() }
            ]
        };
        var layout = new ServerDocumentPaginator().Calculate(content, DocumentStyleDefinition.Gost7322017());
        var start = layout.Blocks[1].PageIndex;
        var end = layout.Blocks[2].PageIndex;
        Assert.True(end - start > 1);
        Assert.Equal(210, layout.Pages[0].WidthMm);
        Assert.All(layout.Pages.Skip(start).Take(end - start), page =>
        {
            Assert.Equal(297, page.WidthMm);
            Assert.Equal(210, page.HeightMm);
        });
        Assert.Equal(210, layout.Pages[end].WidthMm);
    }

    [Fact]
    public async Task InvalidPaperEnumIsRejected()
    {
        var request = new UpdateDocumentRequest
        {
            Content = new() { Blocks = [new() { Type = DocumentBlockType.Paragraph, Text = "Текст",
                PageSetup = new() { Size = (PageSize)999 } }] }
        };
        Assert.False((await new UpdateDocumentRequestValidator().ValidateAsync(request)).IsValid);
    }
}
