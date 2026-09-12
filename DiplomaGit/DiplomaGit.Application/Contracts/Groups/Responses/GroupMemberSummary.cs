using System.Text.Json.Serialization;
using DiplomaGit.Domain.Groups;

namespace DiplomaGit.Application.Contracts.Groups.Responses;

public sealed record GroupMemberSummary
{
    public required Guid UserId { get; init; }

    [JsonConverter(typeof(JsonStringEnumConverter<GroupRole>))]
    public required GroupRole Role { get; init; }
}