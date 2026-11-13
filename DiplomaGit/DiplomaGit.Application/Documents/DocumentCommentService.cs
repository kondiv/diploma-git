using System.Security.Cryptography;
using System.Text;
using DiplomaGit.Application.Collaboration;
using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Notifications;
using ErrorOr;

namespace DiplomaGit.Application.Documents;

public sealed class DocumentCommentService(
    ICurrentUserProvider currentUserProvider,
    IDocumentRepository documents,
    IDocumentCommentRepository comments,
    IGroupRepository groups,
    IDocumentFileStorage storage,
    IDocumentContentCodec codec,
    INotificationRepository notifications,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IDocumentCommentService
{
    private const int MaximumSelectionLength = DocumentComment.MaximumSelectionLength;
    private const string ResolvedNotificationType = "DocumentCommentResolved";
    private const string DeletedUserDisplayName = "Удалённый пользователь";

    public async Task<ErrorOr<CommentRepliesResponse>> ListRepliesAsync(Guid documentId, Guid commentId,
        GetCommentRepliesRequest request, CancellationToken cancellationToken = default)
    {
        var access = await GetAccessAsync(documentId, cancellationToken);
        if (access.IsError) return access.Errors;
        if (!await CanViewAsync(access.Value, cancellationToken)) return DocumentErrors.NotFound;
        if (await comments.GetAsync(documentId, commentId, false, cancellationToken) is null)
            return DocumentCommentErrors.NotFound;
        var rows = await comments.ListRepliesAsync(documentId, commentId, request.Page, request.PageSize, cancellationToken);
        return new CommentRepliesResponse(rows.Take(request.PageSize).ToArray(), rows.Count > request.PageSize,
            await CanCommentAsync(access.Value, cancellationToken));
    }

    public Task<ErrorOr<CommentReplyResponse>> ReplyAsync(Guid documentId, Guid commentId,
        CreateCommentReplyRequest request, CancellationToken cancellationToken = default) =>
        unitOfWork.ExecuteAsync<CommentReplyResponse>(async () =>
        {
            var access = await GetAccessAsync(documentId, cancellationToken);
            if (access.IsError) return access.Errors;
            if (!await CanViewAsync(access.Value, cancellationToken)) return DocumentErrors.NotFound;
            if (!await CanCommentAsync(access.Value, cancellationToken)) return DocumentCommentErrors.Forbidden;
            var root = await comments.GetAsync(documentId, commentId, true, cancellationToken);
            if (root is null) return DocumentCommentErrors.NotFound;
            var reply = await comments.FindReplyAsync(documentId, commentId, access.Value.UserId, request.RequestId, cancellationToken);
            if (reply is null)
            {
                var now = timeProvider.GetUtcNow().UtcDateTime;
                reply = DocumentCommentReply.Create(documentId, commentId, access.Value.UserId, request.RequestId, request.Text, now);
                comments.AddReply(reply);
                root.Reopen(now);
            }
            return new CommentReplyResponse(reply.Id, reply.AuthorUserId, access.Value.DisplayName,
                reply.DeletedAtUtc is null ? reply.Text : string.Empty, reply.CreatedAtUtc, reply.DeletedAtUtc is not null);
        }, cancellationToken);

    public async Task<ErrorOr<IReadOnlyCollection<DocumentCommentResponse>>> ListAsync(
        Guid documentId,
        CancellationToken cancellationToken = default)
    {
        var access = await GetAccessAsync(documentId, cancellationToken);

        if (access.IsError)
            return access.Errors;

        if (!await CanViewAsync(access.Value, cancellationToken))
            return DocumentErrors.NotFound;

        var documentComments = await comments.ListResponsesAsync(documentId, cancellationToken);

        return documentComments.ToErrorOr();
    }

    public async Task<ErrorOr<DocumentCommentResponse>> CreateAsync(
        Guid documentId,
        CreateDocumentCommentRequest request,
        CancellationToken cancellationToken = default)
    {
        var access = await GetAccessAsync(documentId, cancellationToken);

        if (access.IsError)
            return access.Errors;

        if (!await CanViewAsync(access.Value, cancellationToken))
            return DocumentErrors.NotFound;

        if (!await CanCommentAsync(access.Value, cancellationToken))
            return DocumentCommentErrors.Forbidden;

        if (access.Value.Document.StorageKey is null)
            return DocumentCommentErrors.BlockNotFound;

        var file = await storage.DownloadAsync(access.Value.Document.StorageKey, cancellationToken);

        if (file.IsError)
            return file.Errors;

        var commitSha = Hash(file.Value.Content);

        if (!string.Equals(commitSha, request.CommitSha, StringComparison.Ordinal))
            return DocumentCommentErrors.VersionChanged;

        var decoded = codec.Read(file.Value.Content);

        if (decoded.IsError)
            return decoded.Errors;

        var content = DocumentBlockIdentity.Ensure(decoded.Value);
        var block = content.Blocks.SingleOrDefault(candidate => candidate.BlockId == request.BlockId);

        if (block is null)
            return DocumentCommentErrors.BlockNotFound;

        if (!IsValidRange(request, block.Text.Length))
            return DocumentCommentErrors.InvalidRange;

        var snapshot = block.Text[request.RangeStart..request.RangeEnd];

        if (string.IsNullOrWhiteSpace(snapshot))
            return DocumentCommentErrors.InvalidRange;

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var comment = DocumentComment.Create(
            documentId,
            access.Value.UserId,
            commitSha,
            request.BlockId,
            request.RangeStart,
            request.RangeEnd,
            Hash(Encoding.UTF8.GetBytes(snapshot)),
            snapshot,
            request.Text,
            now);

        comments.Add(comment);

        var saved = await unitOfWork.SaveChangesAsync(cancellationToken);

        if (saved.IsError)
            return saved.Errors;

        return ToResponse(comment, access.Value.DisplayName);
    }

    public Task<ErrorOr<DocumentCommentResponse>> ResolveAsync(
        Guid documentId,
        Guid commentId,
        CancellationToken cancellationToken = default) =>
        ChangeStatusAsync(documentId, commentId, CommentStatusChange.Resolve, cancellationToken);

    public Task<ErrorOr<DocumentCommentResponse>> ReopenAsync(
        Guid documentId,
        Guid commentId,
        CancellationToken cancellationToken = default) =>
        ChangeStatusAsync(documentId, commentId, CommentStatusChange.Reopen, cancellationToken);

    public async Task<ErrorOr<Success>> DeleteAsync(
        Guid documentId,
        Guid commentId,
        CancellationToken cancellationToken = default)
    {
        var access = await GetAccessAsync(documentId, cancellationToken);

        if (access.IsError)
            return access.Errors;

        if (!await CanViewAsync(access.Value, cancellationToken))
            return DocumentErrors.NotFound;

        var comment = await comments.GetAsync(documentId, commentId, true, cancellationToken);

        if (comment is null)
            return DocumentCommentErrors.NotFound;

        if (comment.AuthorUserId != access.Value.UserId)
            return DocumentCommentErrors.Forbidden;

        if (comment.Delete(access.Value.UserId, timeProvider.GetUtcNow().UtcDateTime))
        {
            var saved = await unitOfWork.SaveChangesAsync(cancellationToken);

            if (saved.IsError)
                return saved.Errors;
        }

        return Result.Success;
    }

    private async Task<ErrorOr<DocumentCommentResponse>> ChangeStatusAsync(
        Guid documentId,
        Guid commentId,
        CommentStatusChange statusChange,
        CancellationToken cancellationToken)
    {
        var access = await GetAccessAsync(documentId, cancellationToken);

        if (access.IsError)
            return access.Errors;

        if (!await CanViewAsync(access.Value, cancellationToken))
            return DocumentErrors.NotFound;

        var comment = await comments.GetAsync(documentId, commentId, true, cancellationToken);

        if (comment is null)
            return DocumentCommentErrors.NotFound;

        if (!await CanChangeStatusAsync(access.Value, comment, cancellationToken))
            return DocumentCommentErrors.Forbidden;

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var changed = statusChange switch
        {
            CommentStatusChange.Resolve => comment.Resolve(access.Value.UserId, now),
            CommentStatusChange.Reopen => comment.Reopen(now),
            _ => throw new ArgumentOutOfRangeException(nameof(statusChange))
        };

        if (!changed)
            return await BuildResponseAsync(comment, cancellationToken);

        if (statusChange == CommentStatusChange.Resolve)
            await CreateOrRefreshResolvedNotificationAsync(access.Value, comment, now, cancellationToken);

        var saved = await unitOfWork.SaveChangesAsync(cancellationToken);

        if (saved.IsError)
            return saved.Errors;

        return await BuildResponseAsync(comment, cancellationToken);
    }

    private async Task CreateOrRefreshResolvedNotificationAsync(
        CommentAccess access,
        DocumentComment comment,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var notification = await notifications.GetNotificationAsync(
            comment.AuthorUserId,
            ResolvedNotificationType,
            comment.Id,
            cancellationToken);
        var title = $"Комментарий к документу «{access.Document.Title}» отмечен как исправленный";

        if (notification is null)
        {
            notifications.Add(Notification.Create(
                comment.AuthorUserId,
                ResolvedNotificationType,
                comment.Id,
                title,
                now));
            return;
        }

        notification.Refresh(title, now);
    }

    private async Task<DocumentCommentResponse> BuildResponseAsync(
        DocumentComment comment,
        CancellationToken cancellationToken)
    {
        var authorName = await comments.GetAuthorNameAsync(comment.AuthorUserId, cancellationToken)
            ?? DeletedUserDisplayName;

        return ToResponse(comment, authorName);
    }

    private async Task<ErrorOr<CommentAccess>> GetAccessAsync(Guid documentId, CancellationToken cancellationToken)
    {
        var user = await currentUserProvider.GetAsync(cancellationToken);

        if (user.IsError)
            return user.Errors;

        var document = await documents.GetAsync(documentId, false, cancellationToken);

        if (document is null)
            return DocumentErrors.NotFound;

        return new CommentAccess(user.Value.Id, user.Value.DisplayName, document);
    }

    private async Task<bool> CanViewAsync(CommentAccess access, CancellationToken cancellationToken)
    {
        if (access.Document.GroupId is null)
        {
            return access.Document.CreatedByUserId == access.UserId
                || await documents.HasUserAccessAsync(
                    access.Document.Id,
                    access.UserId,
                    permission: null,
                    cancellationToken);
        }

        var group = await groups.GetAsync(
            access.Document.GroupId.Value,
            access.UserId,
            trackChanges: false,
            cancellationToken);

        if (group is null || !group.Group.EnsureMember(access.UserId))
            return false;

        return access.Document.CreatedByUserId == access.UserId
            || group.Group.EnsureCanManage(access.UserId)
            || group.Group.MembersCanViewDocuments
            || IsReviewer(group.Group, access.UserId);
    }

    private async Task<bool> CanCommentAsync(CommentAccess access, CancellationToken cancellationToken)
    {
        if (access.Document.GroupId is not null)
        {
            var group = await groups.GetAsync(access.Document.GroupId.Value, access.UserId, false, cancellationToken);
            return group is not null && group.Group.EnsureMember(access.UserId)
                && (access.Document.CreatedByUserId == access.UserId || group.Group.EnsureCanManage(access.UserId)
                    || IsReviewer(group.Group, access.UserId));
        }

        return access.Document.CreatedByUserId == access.UserId
            || await documents.HasUserAccessAsync(
                access.Document.Id,
                access.UserId,
                DocumentAccessLevel.Comment,
                cancellationToken);
    }

    private async Task<bool> CanChangeStatusAsync(CommentAccess access, DocumentComment comment, CancellationToken cancellationToken)
    {
        var isPersonalDocumentOwner = access.Document.GroupId is null
            && access.Document.CreatedByUserId == access.UserId;

        if (comment.AuthorUserId == access.UserId || isPersonalDocumentOwner)
            return true;

        if (access.Document.GroupId is null)
            return false;

        var group = await groups.GetAsync(
            access.Document.GroupId.Value,
            access.UserId,
            trackChanges: false,
            cancellationToken);

        return group is not null
            && (group.Group.EnsureCanManage(access.UserId) || IsReviewer(group.Group, access.UserId));
    }

    private static bool IsValidRange(CreateDocumentCommentRequest request, int textLength) =>
        request.RangeStart >= 0
        && request.RangeEnd > request.RangeStart
        && request.RangeEnd <= textLength
        && request.RangeEnd - request.RangeStart <= MaximumSelectionLength;

    private static bool IsReviewer(Group group, Guid userId) =>
        group.Members.Any(member => member.UserId == userId && member.Role == GroupRole.Reviewer);

    private static string Hash(byte[] bytes) =>
        Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static DocumentCommentResponse ToResponse(DocumentComment comment, string authorName) => new()
    {
        Id = comment.Id,
        DocumentId = comment.DocumentId,
        AuthorUserId = comment.AuthorUserId,
        AuthorName = authorName,
        CommitSha = comment.CommitSha,
        BlockId = comment.BlockId,
        RangeStart = comment.RangeStart,
        RangeEnd = comment.RangeEnd,
        SelectedTextHash = comment.SelectedTextHash,
        SelectedTextSnapshot = comment.SelectedTextSnapshot,
        Text = comment.DeletedAtUtc is null ? comment.Text : string.Empty,
        Status = comment.Status,
        IsAnchorStale = comment.IsAnchorStale,
        ResolvedByUserId = comment.ResolvedByUserId,
        ResolvedAtUtc = comment.ResolvedAtUtc,
        IsDeleted = comment.DeletedAtUtc is not null,
        DeletedAtUtc = comment.DeletedAtUtc,
        CreatedAtUtc = comment.CreatedAtUtc,
        UpdatedAtUtc = comment.UpdatedAtUtc
    };

    private sealed record CommentAccess(Guid UserId, string DisplayName, Document Document);

    private enum CommentStatusChange
    {
        Resolve,
        Reopen
    }
}
