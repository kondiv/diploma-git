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
    public async Task<ErrorOr<IReadOnlyCollection<DocumentUserAccessResponse>>> ListDocumentUsersAsync(
        Guid documentId,
        CancellationToken cancellationToken = default)
    {
        var context = await GetDocumentContextAsync(documentId, trackChanges: false, cancellationToken);
        if (context.IsError)
            return context.Errors;
        if (context.Value.Document.CreatedByUserId != context.Value.CurrentUserId)
            return DocumentErrors.NotFound;
        if (context.Value.Document.GroupId is not null)
            return DocumentErrors.PersonalAccessOnly;

        return (await documentRepository.ListDocumentUsersAsync(
            documentId,
            context.Value.CurrentUserId,
            cancellationToken)).ToErrorOr();
    }

    public async Task<ErrorOr<CreateDocumentShareLinkResult>> CreateShareLinkAsync(
        Guid documentId,
        CreateDocumentShareLinkRequest request,
        CancellationToken cancellationToken = default)
    {
        var context = await GetDocumentContextAsync(documentId, trackChanges: false, cancellationToken);
        if (context.IsError)
            return context.Errors;
        if (context.Value.Document.CreatedByUserId != context.Value.CurrentUserId)
            return DocumentErrors.NotFound;
        if (context.Value.Document.GroupId is not null)
            return DocumentErrors.PersonalAccessOnly;

        var token = CreateToken();
        var expiresAtUtc = DateTime.UtcNow.Add(ShareLinkLifetime);
        var shareLink = DocumentShareLink.Create(
            documentId,
            context.Value.CurrentUserId,
            HashToken(token),
            request.Permission,
            expiresAtUtc);

        documentRepository.AddShareLink(shareLink);

        return await SaveAsync(
            new CreateDocumentShareLinkResult(
                shareLink.Id,
                documentId,
                request.Permission,
                token,
                expiresAtUtc),
            cancellationToken);
    }

    public async Task<ErrorOr<DocumentShareLinkClaimResponse>> ClaimShareLinkAsync(
        string token,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
            return DocumentErrors.ShareLinkNotFound;

        var currentUser = await currentUserProvider.GetAsync(cancellationToken);
        if (currentUser.IsError)
            return currentUser.Errors;

        var shareLink = await documentRepository.GetShareLinkByTokenHashAsync(
            HashToken(token),
            trackChanges: true,
            cancellationToken);

        if (shareLink is null || shareLink.IsClaimed || shareLink.ExpiresAtUtc <= DateTime.UtcNow)
            return DocumentErrors.ShareLinkNotFound;
        if (shareLink.CreatedByUserId == currentUser.Value.Id)
            return DocumentErrors.CannotClaimOwnShareLink;

        var document = await documentRepository.GetAsync(
            shareLink.DocumentId,
            trackChanges: false,
            cancellationToken);

        if (document is null || document.GroupId is not null)
            return DocumentErrors.ShareLinkNotFound;

        var userAccess = await documentRepository.GetUserAccessAsync(
            document.Id,
            currentUser.Value.Id,
            trackChanges: true,
            cancellationToken);

        if (userAccess is null)
        {
            userAccess = DocumentUserAccess.Create(
                currentUser.Value.Id,
                document.Id,
                shareLink.Permission);
            documentRepository.AddUserAccess(userAccess);
        }
        else
        {
            userAccess.Grant(shareLink.Permission);
        }

        shareLink.Claim(currentUser.Value.Id);

        return await SaveAsync(
            new DocumentShareLinkClaimResponse
            {
                DocumentId = document.Id,
                Permission = shareLink.Permission,
                ClaimedAtUtc = shareLink.ClaimedAtUtc!.Value
            },
            cancellationToken);
    }

    private async Task<bool> CanViewAsync(
        DocumentContext context,
        CancellationToken cancellationToken)
    {
        if (context.Document.GroupId is null)
        {
            if (context.Document.CreatedByUserId == context.CurrentUserId)
                return true;

            return await documentRepository.HasUserAccessAsync(
                context.Document.Id,
                context.CurrentUserId,
                permission: null,
                cancellationToken);
        }

        var groupContext = await groupRepository.GetAsync(
            context.Document.GroupId.Value,
            context.CurrentUserId,
            trackChanges: false,
            cancellationToken);

        if (groupContext is null || !groupContext.Group.EnsureMember(context.CurrentUserId))
            return false;

        return context.Document.CreatedByUserId == context.CurrentUserId
            || CanViewAllGroupDocuments(groupContext.Group, context.CurrentUserId);
    }

    private async Task<bool> CanEditAsync(
        DocumentContext context,
        CancellationToken cancellationToken)
    {
        if (context.Document.GroupId is null)
        {
            if (context.Document.CreatedByUserId == context.CurrentUserId)
                return true;

            return await documentRepository.HasUserAccessAsync(
                context.Document.Id,
                context.CurrentUserId,
                DocumentAccessLevel.Edit,
                cancellationToken);
        }

        var groupContext = await groupRepository.GetAsync(
            context.Document.GroupId.Value,
            context.CurrentUserId,
            trackChanges: false,
            cancellationToken);

        return groupContext is not null
            && groupContext.Group.EnsureMember(context.CurrentUserId)
            && (context.Document.CreatedByUserId == context.CurrentUserId
                || groupContext.Group.EnsureCanManage(context.CurrentUserId));
    }

    private static bool CanViewAllGroupDocuments(Group group, Guid userId)
    {
        if (group.EnsureCanManage(userId) || group.MembersCanViewDocuments)
            return true;

        return group.Members.Any(member =>
            member.UserId == userId && member.Role == GroupRole.Reviewer);
    }

    private static string CreateToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
