using DiplomaGit.Domain.Documents;
using System.Text.Json;
using Xunit;

namespace DiplomaGit.UnitTests.Domain.Documents;

public sealed class DocumentModelTests
{
    [Fact]
    public void GostJsonProducesIndependentValidatedSnapshots()
    {
        var first = DocumentStyleDefinition.Gost7322017();
        var second = DocumentStyleDefinition.Gost7322017();
        DocumentDefinitionValidator.Validate(first);
        Assert.NotSame(first.BlockStyles.Styles, second.BlockStyles.Styles);
        Assert.Equal(12.5m, first.BlockStyles.Get(SemanticBlockKind.NumberedList).List!.LevelIndentStepMm);
        Assert.Equal(TableLayoutDefinition.Gost, first.BlockStyles.Get(SemanticBlockKind.Table).Table);
        var changed = first with { Layout = first.Layout with { Page = first.Layout.Page with { MarginLeftMm = 42 } } };
        Assert.Equal(42, changed.Layout.Page.MarginLeftMm);
        Assert.Equal(30, second.Layout.Page.MarginLeftMm);
    }

    [Fact]
    public void AdditionalHeadingLevelsAreOptionalAndTheirSettingsSurviveSerialization()
    {
        var definition = DocumentStyleDefinition.Gost7322017();
        definition = definition with { BlockStyles = definition.BlockStyles with { Styles = [.. definition.BlockStyles.Styles,
            definition.BlockStyles.Get(SemanticBlockKind.Heading4) with { Kind = SemanticBlockKind.Heading9,
                Paragraph = definition.BlockStyles.Get(SemanticBlockKind.Heading4).Paragraph with { FontFamily = "Arial", FontSizePt = 16 } }] } };
        var stored = DocumentStyle.CreatePersonal("Девять уровней", Guid.CreateVersion7(), definition);
        var restored = DocumentStyle.CreatePersonal("Копия", Guid.CreateVersion7(), stored.FormattingJson);
        Assert.Equal("Arial", restored.Definition.BlockStyles.Get(SemanticBlockKind.Heading9).Paragraph.FontFamily);
        Assert.Equal(16, restored.Definition.BlockStyles.Get(SemanticBlockKind.Heading9).Paragraph.FontSizePt);
    }
    [Fact]
    public void ExistingSchemaTwoStylesGetSafeDefaultsWithoutChangingTheirValues()
    {
        var source = DocumentStyle.CreatePersonal("Старый стиль", Guid.CreateVersion7(), DocumentStyleDefinition.Gost7322017());
        var json = System.Text.Json.Nodes.JsonNode.Parse(source.FormattingJson)!.AsObject();
        json.Remove("inlineStyles");
        foreach (var block in json["blockStyles"]!["styles"]!.AsArray()) block!["paragraph"]!.AsObject().Remove("advanced");
        var restored = DocumentStyle.CreatePersonal("Обновлённый", Guid.CreateVersion7(), json.ToJsonString()).Definition;
        Assert.Equal(source.Definition.Layout.Page.MarginLeftMm, restored.Layout.Page.MarginLeftMm);
        Assert.Equal(source.Definition.BlockStyles.Get(SemanticBlockKind.Body).Paragraph.FontSizePt,
            restored.BlockStyles.Get(SemanticBlockKind.Body).Paragraph.FontSizePt);
        Assert.Equal("#0563C1", restored.InlineStyles.HyperlinkColor);
        Assert.Equal(12.5m, restored.BlockStyles.Get(SemanticBlockKind.Body).Paragraph.Advanced.DefaultTabStopMm);
    }

    private const string Configuration = "{\"schemaVersion\":1}";

    [Fact]
    public void PersonalDocumentKeepsItsCreatorTemplateAndStorageKey()
    {
        // Arrange
        var userId = Guid.CreateVersion7();
        var style = DocumentStyle.CreateSystem("ГОСТ", Configuration);
        var template = DocumentTemplate.CreatePersonal("Курсовая", userId, style, Configuration);

        // Act
        var document = Document.CreatePersonal("Работа", userId, template, "documents/work.docx");

        // Assert
        Assert.Equal(userId, document.CreatedByUserId);
        Assert.Null(document.GroupId);
        Assert.Equal(template.Id, document.TemplateId);
        Assert.Equal(style.Id, template.StyleId);
        Assert.Equal("documents/work.docx", document.StorageKey);
        Assert.Equal("Работа", document.Title);
        Assert.NotEqual(Guid.Empty, document.Id);
    }

    [Fact]
    public void GroupDocumentUsesOnlyItsGroupsTemplate()
    {
        // Arrange
        var groupId = Guid.CreateVersion7();
        var userId = Guid.CreateVersion7();
        var style = DocumentStyle.CreateForGroup("Кафедра", groupId, userId, Configuration);
        var template = DocumentTemplate.CreateForGroup("Диплом", groupId, userId, style, Configuration);

        // Act
        var document = Document.CreateForGroup("Работа", groupId, userId, template, "documents/group.docx");
        var recordedException1 = Record.Exception(() => Document.CreateForGroup("Другая", Guid.CreateVersion7(),
            userId, template, "documents/other.docx"));
        var recordedException2 = Record.Exception(() => Document.CreatePersonal("Личная", userId, template,
            "documents/personal.docx"));

        // Assert
        Assert.Equal(groupId, document.GroupId);
        Assert.Equal(groupId, template.GroupId);
        Assert.Equal(groupId, style.GroupId);
        Assert.IsType<ArgumentException>(recordedException1);
        Assert.IsType<ArgumentException>(recordedException2);
    }

    [Fact]
    public void TemplateAcceptsOnlyAnAccessibleStyle()
    {
        // Arrange
        var userId = Guid.CreateVersion7();
        var groupId = Guid.CreateVersion7();
        var personalStyle = DocumentStyle.CreatePersonal("Личный", userId, Configuration);
        var otherStyle = DocumentStyle.CreatePersonal("Чужой", Guid.CreateVersion7(), Configuration);
        var groupStyle = DocumentStyle.CreateForGroup("Групповой", groupId, userId, Configuration);

        // Act
        var recordedException1 = Record.Exception(() => DocumentTemplate.CreatePersonal("Личный", userId,
            otherStyle, Configuration));
        var recordedException2 = Record.Exception(() => DocumentTemplate.CreateForGroup("Группа", groupId, userId,
            personalStyle, Configuration));
        var recordedException3 = Record.Exception(() => DocumentTemplate.CreateSystem("Системный", personalStyle,
            Configuration));
        var groupTemplate = DocumentTemplate.CreateForGroup("Группа", groupId, userId, groupStyle, Configuration);

        // Assert
        Assert.IsType<ArgumentException>(recordedException1);
        Assert.IsType<ArgumentException>(recordedException2);
        Assert.IsType<ArgumentException>(recordedException3);
        Assert.Equal(groupStyle.Id, groupTemplate.StyleId);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("not-json")]
    public void DefinitionConfigurationRequiresJsonObject(string json)
    {
        // Arrange
        // Inputs are provided by the test parameters or the shared fixture.

        var style = DocumentStyle.CreateSystem("Стиль", Configuration);

        // Act
        var recordedException1 = Record.Exception(() => DocumentStyle.CreateSystem("Стиль", json));

        var recordedException2 = Record.Exception(() => DocumentTemplate.CreatePersonal("Шаблон",
            Guid.CreateVersion7(), style, json));

        // Assert
        Assert.IsType<ArgumentException>(recordedException1);
        Assert.IsType<ArgumentException>(recordedException2);
    }

    [Fact]
    public void StorageKeyMustFitS3LimitInUtf8Bytes()
    {
        // Arrange
        var userId = Guid.CreateVersion7();
        var style = DocumentStyle.CreateSystem("Стиль", Configuration);
        var template = DocumentTemplate.CreatePersonal("Шаблон", userId, style, Configuration);

        // Act
        var recordedException1 = Record.Exception(() => Document.CreatePersonal("Работа", userId, template, " "));
        var recordedException2 = Record.Exception(() => Document.CreatePersonal("Работа", userId, template,
            new string('я', 513)));

        // Assert
        Assert.IsType<ArgumentException>(recordedException1);
        Assert.IsType<ArgumentException>(recordedException2);
    }

    [Fact]
    public void SystemDefinitionsCannotBeChanged()
    {
        // Arrange
        var style = DocumentStyle.CreateSystem("ГОСТ", Configuration);
        var template = DocumentTemplate.CreateSystem("Академическая работа", style, Configuration);

        // Act
        var recordedException1 = Record.Exception(() => style.ReplaceFormattingJson("{}"));
        var recordedException2 = Record.Exception(() => template.ReplaceStructureJson("{}"));
        var recordedException3 = Record.Exception(() => template.ChangeStyle(style));

        // Assert
        Assert.IsType<InvalidOperationException>(recordedException1);
        Assert.IsType<InvalidOperationException>(recordedException2);
        Assert.IsType<InvalidOperationException>(recordedException3);
    }

    [Fact]
    public void TypedStyleIsSerializedAndDeserializedWithoutLosingValues()
    {
        var gost = DocumentStyleDefinition.Gost7322017();
        var body = gost.BlockStyles.Get(SemanticBlockKind.Body);
        var definition = gost with
        {
            Layout = gost.Layout with
            {
                Page = gost.Layout.Page with
                {
                    MarginLeftMm = 25,
                    MarginRightMm = 10
                }
            },
            BlockStyles = gost.BlockStyles with
            {
                Styles =
                [
                    .. gost.BlockStyles.Styles.Where(item => item.Kind != SemanticBlockKind.Body),
                    body with
                    {
                        Paragraph = body.Paragraph with
                        {
                            LineSpacing = new LineSpacingDefinition { Value = 2 },
                            FirstLineIndentMm = 10
                        }
                    }
                ]
            }
        };

        var style = DocumentStyle.CreatePersonal(
            "Настраиваемый",
            Guid.CreateVersion7(),
            definition);

        Assert.Equal(25, style.Definition.Layout.Page.MarginLeftMm);
        Assert.Equal(10, style.Definition.Layout.Page.MarginRightMm);
        Assert.Equal(2, style.Definition.BlockStyles.Get(SemanticBlockKind.Body).Paragraph.LineSpacing.Value);
        Assert.Equal(10, style.Definition.BlockStyles.Get(SemanticBlockKind.Body).Paragraph.FirstLineIndentMm);
    }

    [Fact]
    public void PersonalStylePreservesReusableHeadingSettings()
    {
        var definition = DocumentStyleDefinition.Gost7322017();
        var heading = definition.BlockStyles.Get(SemanticBlockKind.Heading3);
        definition = definition with
        {
            BlockStyles = definition.BlockStyles with
            {
                Styles =
                [
                    .. definition.BlockStyles.Styles.Where(item => item.Kind != SemanticBlockKind.Heading3),
                    heading with
                    {
                        Paragraph = heading.Paragraph with
                        {
                            FontSizePt = 13,
                            Italic = true,
                            SpaceBeforeMm = 6
                        }
                    }
                ]
            }
        };

        var style = DocumentStyle.CreatePersonal("Мои заголовки", Guid.CreateVersion7(), definition);
        var restoredHeading = style.Definition.BlockStyles.Get(SemanticBlockKind.Heading3).Paragraph;

        Assert.Equal(13, restoredHeading.FontSizePt);
        Assert.True(restoredHeading.Italic);
        Assert.Equal(6, restoredHeading.SpaceBeforeMm);
    }

    [Fact]
    public void GostStyleContainsEverySupportedSemanticBlockAndSectionOverride()
    {
        var definition = DocumentStyleDefinition.Gost7322017();
        var heading1 = definition.BlockStyles.Get(SemanticBlockKind.Heading1).Paragraph;
        var heading2 = definition.BlockStyles.Get(SemanticBlockKind.Heading2).Paragraph;
        var figureCaption = definition.BlockStyles.Get(SemanticBlockKind.FigureCaption).Paragraph;
        var tableCaption = definition.BlockStyles.Get(SemanticBlockKind.TableCaption).Paragraph;
        var tableHeader = definition.BlockStyles.Get(SemanticBlockKind.TableHeader).Paragraph;
        var table = definition.BlockStyles.Get(SemanticBlockKind.Table).Table!;

        Assert.Equal(DocumentStyleDefinition.CurrentSchemaVersion, definition.SchemaVersion);
        Assert.Equal(15, definition.Layout.Page.MarginRightMm);
        Assert.Equal(12.7m, definition.Layout.HeaderFooter.FooterDistanceMm);
        Assert.Equal(1, definition.Layout.PageNumbering.StartAt);
        Assert.False(definition.Layout.PageNumbering.ShowOnFirstPage);
        Assert.Equal(14, heading1.FontSizePt);
        Assert.Equal(14, heading2.FontSizePt);
        Assert.Equal(8.47m, heading2.SpaceBeforeMm);
        Assert.Equal(12, figureCaption.FontSizePt);
        Assert.False(figureCaption.Bold);
        Assert.False(tableCaption.Italic);
        Assert.Equal(12, tableHeader.FontSizePt);
        Assert.False(tableHeader.Bold);
        Assert.False(definition.Rules.HeadingNumbering.TrailingPeriod);
        Assert.Equal("—", definition.BlockStyles.Get(SemanticBlockKind.UnorderedList).List!.Marker);
        Assert.Equal("%1)", definition.BlockStyles.Get(SemanticBlockKind.NumberedList).List!.Marker);
        Assert.Equal(1, figureCaption.LineSpacing.Value);
        Assert.Equal(1, tableCaption.LineSpacing.Value);
        Assert.Equal(NumberingScope.Continuous, definition.Rules.ObjectNumbering.Tables.Scope);
        Assert.Equal(12.5m, definition.BlockStyles.Get(SemanticBlockKind.Footnote).Paragraph.FirstLineIndentMm);
        Assert.Equal(1, table.BorderWidthPt);
        Assert.Equal(TableWidthMode.Fixed, table.WidthMode);
        Assert.Equal(
            Enum.GetValues<SemanticBlockKind>().Where(kind => kind <= SemanticBlockKind.TitlePage).Order(),
            definition.BlockStyles.Styles.Select(style => style.Kind).Order());
        Assert.Contains(definition.SectionOverrides,
            item => item.SectionKind == DocumentSectionKind.TitlePage
                && item.PageNumbering?.ShowNumber == false);
        Assert.Contains(definition.SectionOverrides,
            item => item.SectionKind == DocumentSectionKind.Appendix
                && item.RestartObjectNumbering == true);
    }

    [Fact]
    public void TypedStyleRejectsUnsupportedSchemaVersion()
    {
        var definition = DocumentStyleDefinition.Gost7322017() with { SchemaVersion = 1 };

        var exception = Record.Exception(() => DocumentStyle.CreatePersonal(
            "Устаревший стиль",
            Guid.CreateVersion7(),
            definition));

        Assert.IsType<ArgumentException>(exception);
    }

    [Fact]
    public void TypedStyleRejectsNumericEnumValues()
    {
        var json = DocumentStyle.CreatePersonal(
                "Корректный стиль",
                Guid.CreateVersion7(),
                DocumentStyleDefinition.Gost7322017())
            .FormattingJson
            .Replace("\"size\":\"A4\"", "\"size\":0", StringComparison.Ordinal);

        var style = DocumentStyle.CreatePersonal("Некорректный enum", Guid.CreateVersion7(), json);
        var exception = Record.Exception(() => _ = style.Definition);

        Assert.IsType<InvalidOperationException>(exception);
    }

    [Fact]
    public void TypedStyleRejectsUnknownSchemaFields()
    {
        var json = DocumentStyle.CreatePersonal(
                "Корректный стиль",
                Guid.CreateVersion7(),
                DocumentStyleDefinition.Gost7322017())
            .FormattingJson
            .Replace("\"schemaVersion\":2", "\"schemaVersion\":2,\"unknownField\":true",
                StringComparison.Ordinal);

        var style = DocumentStyle.CreatePersonal("Неизвестное поле", Guid.CreateVersion7(), json);
        var exception = Record.Exception(() => _ = style.Definition);

        Assert.IsType<InvalidOperationException>(exception);
    }

    [Fact]
    public void TypedStyleRejectsLineSpacingWithIncompatibleUnit()
    {
        var definition = DocumentStyleDefinition.Gost7322017();
        var body = definition.BlockStyles.Get(SemanticBlockKind.Body);
        definition = definition with
        {
            BlockStyles = definition.BlockStyles with
            {
                Styles =
                [
                    .. definition.BlockStyles.Styles.Where(style => style.Kind != SemanticBlockKind.Body),
                    body with
                    {
                        Paragraph = body.Paragraph with
                        {
                            LineSpacing = new LineSpacingDefinition
                            {
                                Mode = LineSpacingMode.Exact,
                                Value = 18,
                                Unit = MeasurementUnit.Multiplier
                            }
                        }
                    }
                ]
            }
        };

        var exception = Record.Exception(() => DocumentStyle.CreatePersonal(
            "Некорректный интервал",
            Guid.CreateVersion7(),
            definition));

        Assert.IsType<ArgumentException>(exception);
    }

    [Fact]
    public void TypedStylePreservesLegacyConfigurationSnapshot()
    {
        using var legacyDocument = JsonDocument.Parse("""{"schemaVersion":1,"customUniversityOption":42}""");
        var definition = DocumentStyleDefinition.Gost7322017() with
        {
            LegacyConfiguration = legacyDocument.RootElement.Clone()
        };

        var style = DocumentStyle.CreatePersonal("Мигрированный", Guid.CreateVersion7(), definition);

        Assert.Equal(42, style.Definition.LegacyConfiguration?.GetProperty("customUniversityOption").GetInt32());
    }

    [Fact]
    public void SectionResolverAppliesOnlySpecifiedOverrides()
    {
        var definition = DocumentStyleDefinition.Gost7322017();
        var body = definition.BlockStyles.Get(SemanticBlockKind.Body);
        var chapterOverride = definition.SectionOverrides.Single(item => item.SectionKind == DocumentSectionKind.Chapter);
        definition = definition with
        {
            SectionOverrides =
            [
                .. definition.SectionOverrides.Where(item => item.SectionKind != DocumentSectionKind.Chapter),
                chapterOverride with
                {
                    Page = new PageLayoutOverrideDefinition { Orientation = PageOrientation.Landscape },
                    HeaderFooter = new HeaderFooterOverrideDefinition { HeaderText = "Введение" },
                    BlockStyles =
                    [
                        new SemanticBlockStyleOverrideDefinition
                        {
                            Kind = SemanticBlockKind.Body,
                            Paragraph = new ParagraphStyleOverrideDefinition { FontSizePt = 12 }
                        }
                    ]
                }
            ]
        };

        var section = DocumentStyleResolver.Resolve(definition, DocumentSectionKind.Chapter);
        var paragraph = DocumentStyleResolver.ResolveParagraph(
            definition,
            SemanticBlockKind.Body,
            DocumentSectionKind.Chapter);

        Assert.Equal(PageOrientation.Landscape, section.Layout.Page.Orientation);
        Assert.Equal(definition.Layout.Page.MarginLeftMm, section.Layout.Page.MarginLeftMm);
        Assert.Equal("Введение", section.Layout.HeaderFooter.Header.Text);
        Assert.Equal(12, paragraph.FontSizePt);
        Assert.Equal(body.Paragraph.LineSpacing, paragraph.LineSpacing);
    }

    [Fact]
    public void TypedAcademicStructureRoundTripsThroughJson()
    {
        var style = DocumentStyle.CreateSystem(
            "ГОСТ",
            DocumentStyleDefinition.Gost7322017());
        var template = DocumentTemplate.CreateSystem(
            "Курсовая работа",
            style,
            DocumentStructureDefinition.AcademicWork());

        Assert.Contains(template.Structure.Sections, section => section.Key == "introduction");
        Assert.Contains(template.Structure.Sections, section =>
            section.Kind == DocumentSectionKind.Appendix && section.Repeatable);
    }

}
