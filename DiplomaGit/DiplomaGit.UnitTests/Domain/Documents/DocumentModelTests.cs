using DiplomaGit.Domain.Documents;
using Xunit;

namespace DiplomaGit.UnitTests.Domain.Documents;

public sealed class DocumentModelTests
{
    private const string Configuration = "{\"schemaVersion\":1}";

    [Fact]
    public void PersonalDocumentKeepsItsCreatorTemplateAndStorageKey()
    {
        var userId = Guid.CreateVersion7();
        var style = DocumentStyle.CreateSystem("ГОСТ", Configuration);
        var template = DocumentTemplate.CreatePersonal("Курсовая", userId, style, Configuration);
        var document = Document.CreatePersonal("Работа", userId, template, "documents/work.docx");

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
        var groupId = Guid.CreateVersion7();
        var userId = Guid.CreateVersion7();
        var style = DocumentStyle.CreateForGroup("Кафедра", groupId, userId, Configuration);
        var template = DocumentTemplate.CreateForGroup("Диплом", groupId, userId, style, Configuration);
        var document = Document.CreateForGroup("Работа", groupId, userId, template, "documents/group.docx");

        Assert.Equal(groupId, document.GroupId);
        Assert.Equal(groupId, template.GroupId);
        Assert.Equal(groupId, style.GroupId);
        Assert.Throws<ArgumentException>(() => Document.CreateForGroup("Другая", Guid.CreateVersion7(),
            userId, template, "documents/other.docx"));
        Assert.Throws<ArgumentException>(() => Document.CreatePersonal("Личная", userId, template,
            "documents/personal.docx"));
    }

    [Fact]
    public void TemplateAcceptsOnlyAnAccessibleStyle()
    {
        var userId = Guid.CreateVersion7();
        var groupId = Guid.CreateVersion7();
        var personalStyle = DocumentStyle.CreatePersonal("Личный", userId, Configuration);
        var otherStyle = DocumentStyle.CreatePersonal("Чужой", Guid.CreateVersion7(), Configuration);
        var groupStyle = DocumentStyle.CreateForGroup("Групповой", groupId, userId, Configuration);

        Assert.Throws<ArgumentException>(() => DocumentTemplate.CreatePersonal("Личный", userId,
            otherStyle, Configuration));
        Assert.Throws<ArgumentException>(() => DocumentTemplate.CreateForGroup("Группа", groupId, userId,
            personalStyle, Configuration));
        Assert.Throws<ArgumentException>(() => DocumentTemplate.CreateSystem("Системный", personalStyle,
            Configuration));
        Assert.Equal(groupStyle.Id, DocumentTemplate.CreateForGroup("Группа", groupId, userId,
            groupStyle, Configuration).StyleId);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("not-json")]
    public void DefinitionConfigurationRequiresJsonObject(string json)
    {
        Assert.Throws<ArgumentException>(() => DocumentStyle.CreateSystem("Стиль", json));
        var style = DocumentStyle.CreateSystem("Стиль", Configuration);
        Assert.Throws<ArgumentException>(() => DocumentTemplate.CreatePersonal("Шаблон",
            Guid.CreateVersion7(), style, json));
    }

    [Fact]
    public void StorageKeyMustFitS3LimitInUtf8Bytes()
    {
        var userId = Guid.CreateVersion7();
        var style = DocumentStyle.CreateSystem("Стиль", Configuration);
        var template = DocumentTemplate.CreatePersonal("Шаблон", userId, style, Configuration);

        Assert.Throws<ArgumentException>(() => Document.CreatePersonal("Работа", userId, template, " "));
        Assert.Throws<ArgumentException>(() => Document.CreatePersonal("Работа", userId, template,
            new string('я', 513)));
    }

    [Fact]
    public void SystemDefinitionsCannotBeChanged()
    {
        var style = DocumentStyle.CreateSystem("ГОСТ", Configuration);
        var template = DocumentTemplate.CreateSystem("Академическая работа", style, Configuration);

        Assert.Throws<InvalidOperationException>(() => style.ReplaceFormattingJson("{}"));
        Assert.Throws<InvalidOperationException>(() => template.ReplaceStructureJson("{}"));
        Assert.Throws<InvalidOperationException>(() => template.ChangeStyle(style));
    }

    [Fact]
    public void UserAccessAccumulatesIndependentPermissions()
    {
        var access = DocumentUserAccess.Create(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            DocumentAccessLevel.View);

        access.Grant(DocumentAccessLevel.Edit);
        access.Grant(DocumentAccessLevel.Comment);
        access.Grant(DocumentAccessLevel.ManageGit);

        Assert.True(access.CanView);
        Assert.True(access.CanComment);
        Assert.True(access.CanEdit);
        Assert.True(access.CanManageGit);
    }
}
