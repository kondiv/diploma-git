using System.Text.Json.Serialization;
using DiplomaGit.Domain.Groups;

namespace DiplomaGit.Application.Contracts.Groups.Responses;

public sealed record GroupMembershipResponse
{
    public required Guid Id { get; init; }

    public required Guid GroupId { get; init; }

    public required Guid UserId { get; init; }

    public required string Name { get; init; }

    public required bool IsAdmin { get; init; }

    [JsonConverter(typeof(JsonStringEnumConverter<GroupRole>))]
    public required GroupRole Role { get; init; }
}
