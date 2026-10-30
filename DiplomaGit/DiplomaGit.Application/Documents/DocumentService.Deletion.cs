using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Groups;
using ErrorOr;
using System.Security.Cryptography;
using System.Text;

namespace DiplomaGit.Application.Documents;

public sealed partial class DocumentService
{
    public async Task<ErrorOr<Deleted>> DeleteAsync(
        Guid documentId,
        CancellationToken cancellationToken = default) =>
        await DeleteAsync(documentId, expectedGroupId: null, cancellationToken);

    public async Task<ErrorOr<Deleted>> DeleteForGroupAsync(
        Guid groupId,
        Guid documentId,
        CancellationToken cancellationToken = default) =>
        await DeleteAsync(documentId, groupId, cancellationToken);

    private async Task<ErrorOr<Deleted>> DeleteAsync(
        Guid documentId,
        Guid? expectedGroupId,
        CancellationToken cancellationToken)
    {
        var context = await GetDocumentContextAsync(documentId, trackChanges: true, cancellationToken);
        if (context.IsError)
            return context.Errors;

        var document = context.Value.Document;
        if (expectedGroupId is not null && document.GroupId != expectedGroupId)
            return DocumentErrors.NotFound;

        if (document.GroupId is null)
        {
            if (expectedGroupId is not null)
                return DocumentErrors.NotFound;
            if (document.CreatedByUserId != context.Value.CurrentUserId)
                return DocumentErrors.NotFound;
        }
        else
        {
            var groupContext = await groupRepository.GetAsync(
                document.GroupId.Value,
                context.Value.CurrentUserId,
                trackChanges: false,
                cancellationToken);

            if (groupContext is null || !groupContext.Group.EnsureMember(context.Value.CurrentUserId))
                return DocumentErrors.NotFound;
            var ownsDocument = document.CreatedByUserId == context.Value.CurrentUserId;
            if (!ownsDocument && !groupContext.Group.EnsureCanManage(context.Value.CurrentUserId))
                return DocumentErrors.Forbidden;
        }

        var storageKey = document.StorageKey;
        documentRepository.Remove(document);
        var deleteResult = await SaveAsync(Result.Deleted, cancellationToken);
        if (!deleteResult.IsError && storageKey is not null)
            await documentFileStorage.DeleteAsync(storageKey, cancellationToken);

        return deleteResult;
    }
}
