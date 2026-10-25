using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Contracts.Documents.Requests;

public sealed record SaveDocumentTemplateRequest
{
    public required string Name { get; init; }
    public required Guid StyleId { get; init; }
    public required DocumentStructureDefinition Structure { get; init; }
}
