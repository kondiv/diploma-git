using DiplomaGit.Application.Contracts.Groups.Responses;
using DiplomaGit.Domain.Groups;
using DiplomaGit.Application.Users.Mappings;
using DiplomaGit.Application.Users.Models;
using Riok.Mapperly.Abstractions;

namespace DiplomaGit.Application.Groups;

[Mapper(
    AutoUserMappings = false,
    RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public static partial class GroupMapper
{
    public static partial GroupResponse ToResponse(Group source);

    public static partial GroupMembershipResponse ToMembership(
        GroupMember source,
        string name,
        bool isAdmin);

    public static partial GroupMemberSummary ToMemberSummary(
        GroupMember source,
        string name,
        bool isAdmin,
        string? avatarUrl);

    private static partial GroupDetailsResponse ToDetailsResponse(
        Group source,
        IReadOnlyCollection<GroupMemberSummary> members);

    public static GroupDetailsResponse ToDetails(
        Group group,
        IReadOnlyDictionary<Guid, PublicUserProfile> memberProfiles)
    {
        var members = group.Members
            .OrderBy(member => member.UserId)
            .Select(member => ToMemberSummary(
                member,
                memberProfiles[member.UserId].DisplayName,
                member.UserId == group.AdminUserId,
                UserAvatarUrl.Create(member.UserId, memberProfiles[member.UserId].AvatarVersion)))
            .ToArray();

        return ToDetailsResponse(group, members);
    }
}
