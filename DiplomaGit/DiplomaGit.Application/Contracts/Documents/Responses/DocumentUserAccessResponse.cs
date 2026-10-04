namespace DiplomaGit.Application.Contracts.Documents.Responses;

public sealed record DocumentUserAccessResponse
{
    public required Guid UserId { get; init; }
    public required string Name { get; init; }
    public required bool IsOwner { get; init; }
    public required bool CanView { get; init; }
    public required bool CanComment { get; init; }
    public required bool CanEdit { get; init; }
    public required bool CanManageGit { get; init; }
}
