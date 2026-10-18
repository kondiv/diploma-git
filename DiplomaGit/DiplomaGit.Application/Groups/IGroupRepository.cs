using DiplomaGit.Application.Contracts.Groups.Responses;
using DiplomaGit.Application.Contracts.Users.Responses;
using DiplomaGit.Domain.Groups;
using DiplomaGit.Application.Users.Models;

namespace DiplomaGit.Application.Groups;

public interface IGroupRepository
{
    Task<bool> HasMemberWithEmailAsync(
        Guid groupId,
        string normalizedEmail,
        CancellationToken cancellationToken = default);

    Task<GroupContext?> GetAsync(
        Guid groupId,
        Guid currentUserId,
        bool trackChanges,
        CancellationToken cancellationToken = default);

    Task<GroupListResponse> ListAsync(
        Guid userId,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<UserGroupMembershipResponse>> ListMembershipsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetMemberNamesAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, PublicUserProfile>> GetMemberProfilesAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default);

    void Add(Group group);

    void Remove(Group group);
}
