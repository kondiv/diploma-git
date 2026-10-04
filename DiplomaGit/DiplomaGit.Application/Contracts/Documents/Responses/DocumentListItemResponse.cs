namespace DiplomaGit.Application.Contracts.Documents.Responses;

public sealed record DocumentListItemResponse
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public Guid? StyleId { get; init; }
    public Guid? GroupId { get; init; }
    public required DateTime CreatedAtUtc { get; init; }
    public required DateTime UpdatedAtUtc { get; init; }
}
