using System.Text.Json.Serialization;
using DiplomaGit.Domain.Groups;

namespace DiplomaGit.Application.Contracts.Groups.Requests;

public sealed record ChangeGroupMemberRoleRequest
{
    [JsonConverter(typeof(JsonStringEnumConverter<GroupRole>))]
    public required GroupRole Role { get; init; }
}