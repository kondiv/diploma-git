// Проверяет отсутствие искусственной сетки на линейке и сохранение пользовательских табуляторов и отступов.
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Infrastructure.Documents;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using DocumentFormat.OpenXml.Wordprocessing;
using Xunit;

namespace DiplomaGit.UnitTests.Infrastructure.Documents;

public sealed class DocumentTabStopTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExportUsesDocumentTabIntervalWithoutGeneratingRulerMarkers(bool customTab)
    {
        var profile = DocumentStyleDefinition.Gost7322017();
        var body = profile.BlockStyles.Get(SemanticBlockKind.Body);
        body = body with
        {
            Paragraph = body.Paragraph with
            {
                Advanced = body.Paragraph.Advanced with
                {
                    DefaultTabStopMm = 20,
                    Tabs = customTab ? [new TabStopDefinition { PositionMm = 30 }] : []
                }
            }
        };
        profile = profile with
        {
            BlockStyles = profile.BlockStyles with
            {
                Styles = profile.BlockStyles.Styles.Select(item => item.Kind == SemanticBlockKind.Body ? body : item).ToArray()
            }
        };
        var content = new DocumentContent
        {
            Blocks = [new DocumentBlock { Type = DocumentBlockType.Paragraph, Text = "Текст\tпосле табуляции" }]
        };

        var codec = new OfficeImoDocumentContentCodec();
        var result = codec.Write(content, profile);
        Assert.False(result.IsError);
        using var stream = new MemoryStream(result.Value);
        using var word = WordprocessingDocument.Open(stream, false);
        Assert.Empty(new OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Office2013).Validate(word));
        var mainPart = word.MainDocumentPart!;
        var paragraph = mainPart.Document!.Body!.Elements<Paragraph>().First();
        var tabs = paragraph.ParagraphProperties!.Tabs;
        if (customTab)
        {
            Assert.Equal(1701, Assert.Single(tabs!.Elements<TabStop>()).Position!.Value);
        }
        else
        {
            Assert.Null(tabs);
        }
        Assert.Equal("709", paragraph.ParagraphProperties.Indentation!.FirstLine!.Value);
        var settings = mainPart.DocumentSettingsPart!.Settings!;
        Assert.Equal(1134, settings.GetFirstChild<DefaultTabStop>()!.Val!.Value);
        Assert.Equal(content.Blocks.Single().Text, codec.Read(result.Value).Value.Blocks.Single().Text);
    }
}
