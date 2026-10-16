namespace DiplomaGit.Application.Contracts.Groups.Responses;

public sealed record GroupListResponse
{
    public required IReadOnlyCollection<GroupSummaryResponse> Items { get; init; }
    
    public required int Page { get; init; }
    
    public required int PageSize { get; init; }
    
    public required int TotalCount { get; init; }
}