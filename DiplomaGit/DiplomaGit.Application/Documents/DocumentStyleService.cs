using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Domain.Documents;
using ErrorOr;

namespace DiplomaGit.Application.Documents;

public sealed class DocumentStyleService(
    ICurrentUserProvider currentUserProvider,
    IDocumentRepository documentRepository,
    IGroupRepository groupRepository,
    IUnitOfWork unitOfWork) : IDocumentStyleService
{
    public async Task<ErrorOr<IReadOnlyCollection<DocumentStyleResponse>>> ListAsync(
        Guid? groupId,
        CancellationToken cancellationToken = default)
    {
        var currentUser = await currentUserProvider.GetAsync(cancellationToken);
        if (currentUser.IsError)
            return currentUser.Errors;

        if (groupId is { } selectedGroupId)
        {
            var group = await groupRepository.GetAsync(
                selectedGroupId,
                currentUser.Value.Id,
                trackChanges: false,
                cancellationToken);
            if (group is null || !group.Group.EnsureMember(currentUser.Value.Id))
                return DocumentErrors.GroupNotFound;
        }

        var styles = await documentRepository.ListAvailableStylesAsync(
            currentUser.Value.Id,
            groupId,
            cancellationToken);
        return styles.Select(DocumentMapper.ToStyleResponse).ToArray();
    }

    public async Task<ErrorOr<DocumentStyleResponse>> CreatePersonalAsync(
        CreateDocumentStyleRequest request,
        CancellationToken cancellationToken = default)
    {
        var currentUser = await currentUserProvider.GetAsync(cancellationToken);
        if (currentUser.IsError)
            return currentUser.Errors;

        var style = DocumentStyle.CreatePersonal(
            request.Name,
            currentUser.Value.Id,
            request.Definition);
        documentRepository.AddStyle(style);
        return await SaveAsync(style, cancellationToken);
    }

    public async Task<ErrorOr<DocumentStyleResponse>> CreateForGroupAsync(
        Guid groupId,
        CreateDocumentStyleRequest request,
        CancellationToken cancellationToken = default)
    {
        var currentUser = await currentUserProvider.GetAsync(cancellationToken);
        if (currentUser.IsError)
            return currentUser.Errors;

        var group = await groupRepository.GetAsync(
            groupId,
            currentUser.Value.Id,
            trackChanges: false,
            cancellationToken);
        if (group is null || !group.Group.EnsureCanManage(currentUser.Value.Id))
            return DocumentErrors.Forbidden;

        var style = DocumentStyle.CreateForGroup(
            request.Name,
            groupId,
            currentUser.Value.Id,
            request.Definition);
        documentRepository.AddStyle(style);
        return await SaveAsync(style, cancellationToken);
    }

    public async Task<ErrorOr<DocumentStyleResponse>> UpdateAsync(
        Guid styleId,
        UpdateDocumentStyleRequest request,
        CancellationToken cancellationToken = default)
    {
        var currentUser = await currentUserProvider.GetAsync(cancellationToken);
        if (currentUser.IsError)
            return currentUser.Errors;

        var style = await documentRepository.GetStyleAsync(
            styleId,
            trackChanges: true,
            cancellationToken);
        if (style is null || style.IsSystem)
            return DocumentErrors.StyleNotFound;

        if (style.GroupId is { } groupId)
        {
            var group = await groupRepository.GetAsync(
                groupId,
                currentUser.Value.Id,
                trackChanges: false,
                cancellationToken);
            if (group is null || !group.Group.EnsureCanManage(currentUser.Value.Id))
                return DocumentErrors.Forbidden;
        }
        else if (style.CreatedByUserId != currentUser.Value.Id)
        {
            return DocumentErrors.StyleNotFound;
        }

        style.Rename(request.Name);
        style.ReplaceDefinition(request.Definition);
        return await SaveAsync(style, cancellationToken);
    }

    private async Task<ErrorOr<DocumentStyleResponse>> SaveAsync(
        DocumentStyle style,
        CancellationToken cancellationToken)
    {
        var saved = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (!saved.IsError)
            return DocumentMapper.ToStyleResponse(style);

        unitOfWork.ClearTrackedChanges();
        return saved.Errors;
    }

}
