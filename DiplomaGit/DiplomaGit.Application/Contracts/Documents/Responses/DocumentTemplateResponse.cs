using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Contracts.Documents.Responses;

public sealed record DocumentTemplateResponse
{
    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public required Guid StyleId { get; init; }
    public Guid? GroupId { get; init; }
    public required bool IsSystem { get; init; }
    public required DocumentStructureDefinition Structure { get; init; }
}
