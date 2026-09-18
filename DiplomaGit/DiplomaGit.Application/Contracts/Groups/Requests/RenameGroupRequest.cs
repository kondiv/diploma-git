namespace DiplomaGit.Application.Contracts.Groups.Requests;

public sealed record RenameGroupRequest
{
    public required string Name { get; init; }
}