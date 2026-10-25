using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Domain.Documents;
using ErrorOr;

namespace DiplomaGit.Application.Documents;

public sealed class DocumentTemplateService(ICurrentUserProvider currentUser, IDocumentTemplateRepository templates,
    IDocumentRepository documents, IGroupRepository groups, IUnitOfWork work) : IDocumentTemplateService
{
    public async Task<ErrorOr<IReadOnlyCollection<DocumentTemplateResponse>>> ListAsync(Guid? groupId, CancellationToken cancellationToken = default)
    {
        var user = await currentUser.GetAsync(cancellationToken);
        if (user.IsError) return user.Errors;

        if (groupId is { } id)
        {
            var group = await groups.GetAsync(id, user.Value.Id, false, cancellationToken);
            if (group is null || !group.Group.EnsureMember(user.Value.Id)) return DocumentErrors.GroupNotFound;
        }

        var available = await templates.ListAvailableAsync(user.Value.Id, groupId, cancellationToken);
        return available.Select(DocumentMapper.ToTemplateResponse).ToArray();
    }

    public async Task<ErrorOr<DocumentTemplateResponse>> CreateAsync(Guid? groupId, SaveDocumentTemplateRequest request, CancellationToken cancellationToken = default)
    {
        var user = await currentUser.GetAsync(cancellationToken);
        if (user.IsError) return user.Errors;

        if (groupId is { } id)
        {
            var group = await groups.GetAsync(id, user.Value.Id, false, cancellationToken);
            if (group is null || !group.Group.EnsureCanManage(user.Value.Id)) return DocumentErrors.Forbidden;
        }

        var style = await documents.GetStyleAsync(request.StyleId, false, cancellationToken);
        if (style is null || !AllowedStyle(style, user.Value.Id, groupId)) return DocumentErrors.StyleNotFound;

        var template = groupId is { } selectedGroup
            ? DocumentTemplate.CreateForGroup(request.Name, selectedGroup, user.Value.Id, style, request.Structure)
            : DocumentTemplate.CreatePersonal(request.Name, user.Value.Id, style, request.Structure);
        templates.Add(template);
        return await SaveAsync(template, cancellationToken);
    }

    public async Task<ErrorOr<DocumentTemplateResponse>> UpdateAsync(Guid templateId, SaveDocumentTemplateRequest request, CancellationToken cancellationToken = default)
    {
        var user = await currentUser.GetAsync(cancellationToken);
        if (user.IsError) return user.Errors;

        var template = await templates.GetAsync(templateId, true, cancellationToken);
        if (template is null || template.IsSystem) return DocumentErrors.TemplateNotFound;

        if (template.GroupId is { } groupId)
        {
            var group = await groups.GetAsync(groupId, user.Value.Id, false, cancellationToken);
            if (group is null || !group.Group.EnsureCanManage(user.Value.Id)) return DocumentErrors.Forbidden;
        }
        else if (template.CreatedByUserId != user.Value.Id) return DocumentErrors.TemplateNotFound;

        var style = await documents.GetStyleAsync(request.StyleId, false, cancellationToken);
        if (style is null || !AllowedStyle(style, user.Value.Id, template.GroupId)) return DocumentErrors.StyleNotFound;

        template.Rename(request.Name);
        template.ChangeStyle(style);
        template.ReplaceStructure(request.Structure);
        return await SaveAsync(template, cancellationToken);
    }

    private static bool AllowedStyle(DocumentStyle style, Guid userId, Guid? groupId) => style.IsSystem
        || (groupId is null ? style.GroupId is null && style.CreatedByUserId == userId : style.GroupId == groupId);

    private async Task<ErrorOr<DocumentTemplateResponse>> SaveAsync(DocumentTemplate template, CancellationToken cancellationToken)
    {
        var saved = await work.SaveChangesAsync(cancellationToken);
        if (!saved.IsError) return DocumentMapper.ToTemplateResponse(template);
        work.ClearTrackedChanges();
        return saved.Errors;
    }
}
