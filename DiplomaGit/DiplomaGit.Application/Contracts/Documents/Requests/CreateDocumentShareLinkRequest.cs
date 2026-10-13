using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Contracts.Documents.Requests;

public sealed record CreateDocumentShareLinkRequest
{
    public required DocumentAccessLevel Permission { get; init; }
}
