using System.Text.Json.Serialization;
using DiplomaGit.Domain.Groups;

namespace DiplomaGit.Application.Contracts.Groups.Requests;

public sealed record AddGroupMemberRequest
{
    public required Guid UserId { get; init; }

    [JsonConverter(typeof(JsonStringEnumConverter<GroupRole>))]
    public GroupRole Role { get; init; } = GroupRole.Member;
}