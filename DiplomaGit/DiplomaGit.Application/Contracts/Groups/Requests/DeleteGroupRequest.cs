namespace DiplomaGit.Application.Contracts.Groups.Requests;

public sealed record DeleteGroupRequest
{
    public required string ConfirmationName { get; init; }
}
