using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Contracts.Documents.Requests;

public sealed record UpdateDocumentStyleRequest
{
    public required string Name { get; init; }
    public required DocumentStyleDefinition Definition { get; init; }
}
