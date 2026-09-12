namespace DiplomaGit.Application.Contracts.Groups.Responses;

public sealed record GroupSummaryResponse
{
    public required Guid Id { get; init; }
    
    public required string Name { get; init; }
    
    public required DateTime CreatedAt { get; init; }
    
    public required DateTime UpdatedAt { get; init; }
    
    public required int MembersCount { get; init; }
}