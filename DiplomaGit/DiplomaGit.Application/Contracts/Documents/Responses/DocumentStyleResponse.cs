using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Contracts.Documents.Responses;

public sealed record DocumentStyleResponse
{
    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public Guid? CreatedByUserId { get; init; }
    public Guid? GroupId { get; init; }
    public required bool IsSystem { get; init; }
    public required DocumentStyleDefinition Definition { get; init; }
}
