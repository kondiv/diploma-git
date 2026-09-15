namespace DiplomaGit.Application.Contracts.Groups.Requests;

public sealed record CreateGroupRequest
{
    public required string Name { get; init; }
}