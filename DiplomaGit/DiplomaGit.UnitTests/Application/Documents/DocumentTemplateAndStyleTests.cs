using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Documents;
using DiplomaGit.Application.Documents.Validation;
using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Users;
using DiplomaGit.Domain.Groups;
using ErrorOr;
using Moq;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Documents;

public sealed class DocumentTemplateAndStyleTests
{
    [Fact]
    public async Task GroupTemplateCreationRequiresManagementPermission()
    {
        var member = User.Create("https://test", "member", "member", "Участник", null, false);
        var adminId = Guid.CreateVersion7();
        var group = Group.Create("Группа", adminId);
        group.AddMember(adminId, member.Id);
        var current = new Mock<ICurrentUserProvider>();
        current.Setup(provider => provider.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ErrorOr<User>)member);
        var groups = new Mock<IGroupRepository>();
        groups.Setup(repo => repo.GetAsync(group.Id, member.Id, false, It.IsAny<CancellationToken>())).ReturnsAsync(new GroupContext(member.Id, group));
        var templates = new Mock<IDocumentTemplateRepository>();
        var service = new DocumentTemplateService(current.Object, templates.Object, new Mock<IDocumentRepository>().Object, groups.Object, new Mock<IUnitOfWork>().Object);
        var result = await service.CreateAsync(group.Id, new() { Name = "Чужие правила", StyleId = Guid.CreateVersion7(), Structure = DocumentStructureDefinition.AcademicWork() });
        Assert.Equal("Documents.Forbidden", result.FirstError.Code);
        templates.Verify(repo => repo.Add(It.IsAny<DocumentTemplate>()), Times.Never);
    }
    [Fact]
    public void TemplateCreatesOrderedEditableBlocksAndExplicitHeadingLevels()
    {
        var structure = new DocumentStructureDefinition { Sections = [
            new() { Key = "contents", Title = "СОДЕРЖАНИЕ", Kind = DocumentSectionKind.TableOfContents },
            new() { Key = "intro", Title = "ВВЕДЕНИЕ", Kind = DocumentSectionKind.Structural },
            new() { Key = "chapter", Title = "Глава", Kind = DocumentSectionKind.Chapter, HeadingLevel = 1, Children = [
                new() { Key = "child", Title = "Подраздел", Kind = DocumentSectionKind.Chapter, HeadingLevel = 5 } ] }
        ] };
        var blocks = DocumentContentFactory.FromTemplate(structure).Blocks.ToArray();
        Assert.Equal(DocumentBlockType.TableOfContents, blocks[0].Type);
        Assert.DoesNotContain(blocks, block => block.Text == "СОДЕРЖАНИЕ");
        Assert.Equal("ВВЕДЕНИЕ", blocks[1].Text);
        Assert.Equal(DocumentBlockType.Heading1, blocks[3].Type);
        Assert.Equal(DocumentBlockType.Heading5, blocks[5].Type);
        Assert.Equal(DocumentBlockType.Paragraph, blocks[6].Type);
    }

    [Fact]
    public async Task StyleDeletionProtectsSystemForeignAndUsedStyles()
    {
        var user = User.Create("https://test", "subject", "name", "Имя", null, false);
        var current = new Mock<ICurrentUserProvider>();
        current.Setup(provider => provider.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ErrorOr<User>)user);
        var repository = new Mock<IDocumentRepository>();
        var work = new Mock<IUnitOfWork>();
        work.Setup(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ErrorOr<Success>)Result.Success);
        var service = new DocumentStyleService(current.Object, repository.Object, new Mock<IGroupRepository>().Object, work.Object);
        var style = DocumentStyle.CreatePersonal("Личный", user.Id, DocumentStyleDefinition.Gost7322017());
        repository.Setup(repo => repo.GetStyleAsync(style.Id, true, It.IsAny<CancellationToken>())).ReturnsAsync(style);
        repository.Setup(repo => repo.IsStyleInUseAsync(style.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        Assert.Equal("Documents.StyleInUse", (await service.DeleteAsync(style.Id)).FirstError.Code);
        repository.Verify(repo => repo.RemoveStyle(It.IsAny<DocumentStyle>()), Times.Never);
        repository.Setup(repo => repo.IsStyleInUseAsync(style.Id, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        Assert.False((await service.DeleteAsync(style.Id)).IsError);
        repository.Verify(repo => repo.RemoveStyle(style), Times.Once);

        var foreign = DocumentStyle.CreatePersonal("Чужой", Guid.CreateVersion7(), DocumentStyleDefinition.Gost7322017());
        repository.Setup(repo => repo.GetStyleAsync(foreign.Id, true, It.IsAny<CancellationToken>())).ReturnsAsync(foreign);
        Assert.Equal("Documents.StyleNotFound", (await service.DeleteAsync(foreign.Id)).FirstError.Code);
        var system = DocumentStyle.CreateSystem("Системный", DocumentStyleDefinition.Gost7322017());
        repository.Setup(repo => repo.GetStyleAsync(system.Id, true, It.IsAny<CancellationToken>())).ReturnsAsync(system);
        Assert.Equal("Documents.StyleNotFound", (await service.DeleteAsync(system.Id)).FirstError.Code);
    }

    [Fact]
    public async Task TemplateValidatorRejectsRepeatedContentsAndInvalidHeadingLevels()
    {
        var request = new SaveDocumentTemplateRequest { Name = "Шаблон", StyleId = Guid.CreateVersion7(), Structure = new()
        {
            Sections = [new() { Key = "first", Title = "Содержание", Kind = DocumentSectionKind.TableOfContents },
                new() { Key = "second", Title = "Содержание", Kind = DocumentSectionKind.TableOfContents }]
        } };
        var validator = new SaveDocumentTemplateRequestValidator();
        Assert.False((await validator.ValidateAsync(request)).IsValid);
        Assert.False((await validator.ValidateAsync(request with { Structure = new() { Sections = [
            new() { Key = "heading", Title = "Заголовок", Kind = DocumentSectionKind.Chapter, HeadingLevel = 10 }] } })).IsValid);
    }
}
