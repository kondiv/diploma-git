using DiplomaGit.Application.Contracts.Groups.Responses;
using DiplomaGit.Domain.Groups;

namespace DiplomaGit.Application.Groups;

public static class GroupMapper
{
    public static GroupResponse ToResponse(Group group) => new()
    {
        Id = group.Id, Name = group.Name, CreatedByUserId = group.CreatedByUserId,
        AdminUserId = group.AdminUserId, PendingAdminUserId = group.PendingAdminUserId,
        MembersCanViewDocuments = group.MembersCanViewDocuments, Status = group.Status,
        CreatedAtUtc = group.CreatedAtUtc, UpdatedAtUtc = group.UpdatedAtUtc
    };

    public static GroupMembershipResponse ToMembership(Group group, GroupMember member, string name) => new()
    {
        Id = member.Id, GroupId = group.Id, UserId = member.UserId, Name = name,
        IsAdmin = member.UserId == group.AdminUserId, Role = member.Role
    };

    public static GroupDetailsResponse ToDetails(Group group, IReadOnlyDictionary<Guid, string> names) => new()
    {
        Id = group.Id, Name = group.Name, CreatedByUserId = group.CreatedByUserId,
        AdminUserId = group.AdminUserId, PendingAdminUserId = group.PendingAdminUserId,
        MembersCanViewDocuments = group.MembersCanViewDocuments, Status = group.Status,
        CreatedAtUtc = group.CreatedAtUtc, UpdatedAtUtc = group.UpdatedAtUtc,
        Members = group.Members.OrderBy(m => m.UserId).Select(m => new GroupMemberSummary
        {
            UserId = m.UserId, Name = names[m.UserId], IsAdmin = m.UserId == group.AdminUserId, Role = m.Role
        }).ToArray()
    };
}
