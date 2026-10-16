namespace DiplomaGit.Application.Contracts.Groups.Requests;

public sealed record TransferGroupAdministrationRequest
{
    public required Guid TargetUserId { get; init; }
}
