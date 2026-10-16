namespace DiplomaGit.Application.Contracts.Documents.Responses;

public sealed record DocumentResponse
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public Guid? StyleId { get; init; }
}
