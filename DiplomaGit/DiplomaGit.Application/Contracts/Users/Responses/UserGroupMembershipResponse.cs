using System.Text.Json.Serialization;
using DiplomaGit.Domain.Groups;

namespace DiplomaGit.Application.Contracts.Users.Responses;

public sealed record UserGroupMembershipResponse
{
    public required Guid GroupId { get; init; }

    public required string GroupName { get; init; }

    public required bool IsAdmin { get; init; }

    [JsonConverter(typeof(JsonStringEnumConverter<GroupRole>))]
    public required GroupRole Role { get; init; }
}
