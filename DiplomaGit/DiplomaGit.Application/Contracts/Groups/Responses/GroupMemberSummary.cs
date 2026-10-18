using System.Text.Json.Serialization;
using DiplomaGit.Domain.Groups;

namespace DiplomaGit.Application.Contracts.Groups.Responses;

public sealed record GroupMemberSummary
{
    public required Guid UserId { get; init; }

    public required string Name { get; init; }

    public string? AvatarUrl { get; init; }

    public required bool IsAdmin { get; init; }

    [JsonConverter(typeof(JsonStringEnumConverter<GroupRole>))]
    public required GroupRole Role { get; init; }
}
