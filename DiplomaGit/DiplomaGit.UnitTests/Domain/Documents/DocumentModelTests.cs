using DiplomaGit.Domain.Documents;
using Xunit;

namespace DiplomaGit.UnitTests.Domain.Documents;

public sealed class DocumentModelTests
{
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

}
