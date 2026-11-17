using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Contracts.Documents.Requests;

public sealed record PreviewDocumentStyleRequest
{
    public required DocumentStyleDefinition Definition { get; init; }
}
