using DiplomaGit.Application.Contracts.Groups.Responses;
using DiplomaGit.Application.Contracts.Users.Responses;
using DiplomaGit.Domain.Groups;
using ErrorOr;

namespace DiplomaGit.Application.Groups;

public interface IGroupRepository
{
    Task<ErrorOr<GroupResponse>> CreateAsync(Group group, CancellationToken cancellationToken);
    Task<Group?> GetAsync(Guid groupId, CancellationToken cancellationToken);
    Task<GroupListResponse> ListAsync(Guid userId, string? search, int page, int pageSize, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<UserGroupMembershipResponse>> ListMembershipsAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<Guid, string>> GetMemberNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);
    // The callback and persistence execute under the same database transaction and group lock.
    Task<ErrorOr<T>> MutateAsync<T>(Guid groupId, Func<Group, Task<ErrorOr<T>>> mutation, CancellationToken cancellationToken);
}
