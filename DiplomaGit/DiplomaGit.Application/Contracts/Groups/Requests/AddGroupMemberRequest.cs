namespace DiplomaGit.Application.Contracts.Groups.Requests;

public sealed record AddGroupMemberRequest
{
    public required Guid UserId { get; init; }
}
