using DiplomaGit.Application.Contracts.Groups.Responses;
using DiplomaGit.Application.Contracts.Users.Responses;
using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Users.Mappings;
using DiplomaGit.Application.Users.Models;
using DiplomaGit.Domain.Groups;
using Microsoft.EntityFrameworkCore;

namespace DiplomaGit.Infrastructure.Persistence.Repositories;

public sealed class GroupRepository(AppDbContext dbContext) : IGroupRepository
{
    public Task<bool> HasMemberWithEmailAsync(
        Guid groupId,
        string normalizedEmail,
        CancellationToken cancellationToken = default) =>
        dbContext.GroupMembers
            .Where(member => member.GroupId == groupId)
            .Join(dbContext.Users, member => member.UserId, user => user.Id, (member, user) => user)
            .AnyAsync(user => user.NormalizedEmail == normalizedEmail, cancellationToken);

    public async Task<GroupContext?> GetAsync(
        Guid groupId,
        Guid currentUserId,
        bool trackChanges,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Groups
            .Include(group => group.Members)
            .AsQueryable();

        if (!trackChanges)
            query = query.AsNoTracking();

        var group = await query.SingleOrDefaultAsync(
            group => group.Id == groupId,
            cancellationToken);

        return group is null
            ? null
            : new GroupContext(currentUserId, group);
    }

    public async Task<GroupListResponse> ListAsync(
        Guid userId,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Groups
            .AsNoTracking()
            .Where(group => group.Members.Any(member => member.UserId == userId));

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(group => group.Name.Contains(search));

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(group => group.CreatedAtUtc)
            .ThenBy(group => group.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(group => new GroupSummaryResponse
            {
                Id = group.Id,
                Name = group.Name,
                CreatedByUserId = group.CreatedByUserId,
                AdminUserId = group.AdminUserId,
                MembersCanViewDocuments = group.MembersCanViewDocuments,
                Status = group.Status,
                CreatedAtUtc = group.CreatedAtUtc,
                UpdatedAtUtc = group.UpdatedAtUtc,
                MembersCount = group.Members.Count
            })
            .ToArrayAsync(cancellationToken);

        return new GroupListResponse
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<IReadOnlyCollection<UserGroupMembershipResponse>> ListMembershipsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.GroupMembers
            .AsNoTracking()
            .Where(member => member.UserId == userId)
            .Join(
                dbContext.Groups.AsNoTracking(),
                member => member.GroupId,
                group => group.Id,
                (member, group) => new { Member = member, Group = group })
            .OrderByDescending(item => item.Group.CreatedAtUtc)
            .ThenBy(item => item.Group.Id)
            .Select(item => new UserGroupMembershipResponse
            {
                GroupId = item.Group.Id,
                GroupName = item.Group.Name,
                IsAdmin = item.Group.AdminUserId == userId,
                Role = item.Member.Role
            })
            .ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetMemberNamesAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Users
            .AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .ToDictionaryAsync(
                user => user.Id,
                user => user.DisplayName,
                cancellationToken);
    }

    public void Add(Group group) => dbContext.Groups.Add(group);

    public async Task<IReadOnlyDictionary<Guid, PublicUserProfile>> GetMemberProfilesAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        var users = await dbContext.Users.AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .ToArrayAsync(cancellationToken);
        return users.ToDictionary(user => user.Id, UserMapper.ToPublicProfile);
    }

    public void Remove(Group group) => dbContext.Groups.Remove(group);
}
