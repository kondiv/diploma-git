using System.Data;
using DiplomaGit.Application.Common.Errors;
using DiplomaGit.Application.Contracts.Groups.Responses;
using DiplomaGit.Application.Contracts.Users.Responses;
using DiplomaGit.Application.Groups;
using DiplomaGit.Domain.Groups;
using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DiplomaGit.Infrastructure.Persistence.Repositories;

public sealed class GroupRepository(AppDbContext db) : IGroupRepository
{
    public async Task<ErrorOr<GroupResponse>> CreateAsync(Group group, CancellationToken cancellationToken)
    {
        db.Groups.Add(group);
        var result = await ((Application.Common.Interfaces.IUnitOfWork)db).SaveChangesAsync(cancellationToken);
        return result.IsError ? result.Errors : GroupMapper.ToResponse(group);
    }

    public Task<Group?> GetAsync(Guid groupId, CancellationToken cancellationToken) =>
        db.Groups.AsNoTracking().Include(g => g.Members).SingleOrDefaultAsync(g => g.Id == groupId, cancellationToken);

    public async Task<GroupListResponse> ListAsync(Guid userId, string? search, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.Groups.AsNoTracking().Where(g => g.Members.Any(m => m.UserId == userId));
        if (!string.IsNullOrEmpty(search)) query = query.Where(g => g.Name.Contains(search));
        var count = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(g => g.CreatedAtUtc).ThenBy(g => g.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(g => new GroupSummaryResponse
            {
                Id = g.Id, Name = g.Name, CreatedByUserId = g.CreatedByUserId, AdminUserId = g.AdminUserId,
                MembersCanViewDocuments = g.MembersCanViewDocuments, Status = g.Status,
                CreatedAtUtc = g.CreatedAtUtc, UpdatedAtUtc = g.UpdatedAtUtc, MembersCount = g.Members.Count
            }).ToArrayAsync(cancellationToken);
        return new GroupListResponse { Items = items, Page = page, PageSize = pageSize, TotalCount = count };
    }

    public async Task<IReadOnlyCollection<UserGroupMembershipResponse>> ListMembershipsAsync(Guid userId, CancellationToken cancellationToken) =>
        await (from member in db.GroupMembers.AsNoTracking()
               join g in db.Groups.AsNoTracking() on member.GroupId equals g.Id
               where member.UserId == userId
               orderby g.CreatedAtUtc descending, g.Id
               select new UserGroupMembershipResponse
               {
                   GroupId = g.Id, GroupName = g.Name, IsAdmin = g.AdminUserId == userId, Role = member.Role
               }).ToArrayAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, string>> GetMemberNamesAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken) =>
        await (from user in db.Users.AsNoTracking()
               where userIds.Contains(user.Id)
               select new { user.Id, user.DisplayName }).ToDictionaryAsync(x => x.Id, x => x.DisplayName, cancellationToken);

    public async Task<ErrorOr<T>> MutateAsync<T>(Guid groupId, Func<Group, Task<ErrorOr<T>>> mutation, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            // Lock the aggregate before reading members: concurrent joins must see the updated count.
            var group = await db.Groups.FromSqlInterpolated($"SELECT * FROM groups WHERE id = {groupId} FOR UPDATE")
                .SingleOrDefaultAsync(cancellationToken);
            if (group is null) return GroupService.NotFound;
            await db.Entry(group).Collection(g => g.Members).LoadAsync(cancellationToken);
            var result = await mutation(group);
            if (result.IsError) return result.Errors;

            // The partial unique index is immediate. Demote the previous Manager first, within this
            // transaction, so EF's update ordering cannot transiently create two Managers.
            db.ChangeTracker.DetectChanges();
            var demotedManagers = db.ChangeTracker.Entries<GroupMember>()
                .Where(e => e.State == EntityState.Modified
                    && e.Property(m => m.Role).OriginalValue == GroupRole.Manager
                    && e.Entity.Role != GroupRole.Manager).ToArray();
            foreach (var entry in demotedManagers)
            {
                var memberId = entry.Entity.Id;
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE group_members SET role = 'Member' WHERE id = {memberId}", cancellationToken);
            }
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (DbUpdateConcurrencyException) { return PersistenceErrors.ConcurrencyConflict; }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation })
        {
            return Error.Conflict("Groups.ConcurrentChange", "Состав группы изменился. Обновите данные и повторите запрос.");
        }
        finally
        {
            // Prevent failed domain changes from being saved later by another scoped service.
            db.ChangeTracker.Clear();
        }
    }
}

