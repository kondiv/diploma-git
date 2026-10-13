using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Contracts.Documents.Requests;

public sealed record CreateDocumentStyleRequest
{
    public required string Name { get; init; }
    public required DocumentStyleDefinition Definition { get; init; }
}
