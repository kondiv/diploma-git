using System.Text.Json.Serialization;
using DiplomaGit.Domain.Groups;

namespace DiplomaGit.Application.Contracts.Groups.Responses;

public sealed record GroupDetailsResponse
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    public required Guid CreatedByUserId { get; init; }

    public required Guid AdminUserId { get; init; }

    public Guid? PendingAdminUserId { get; init; }

    public required bool MembersCanViewDocuments { get; init; }

    [JsonConverter(typeof(JsonStringEnumConverter<GroupLifecycleStatus>))]
    public required GroupLifecycleStatus Status { get; init; }

    public required DateTime CreatedAtUtc { get; init; }

    public required DateTime UpdatedAtUtc { get; init; }

    public required IReadOnlyCollection<GroupMemberSummary> Members { get; init; }
}
