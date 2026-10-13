namespace DiplomaGit.Application.Contracts.Documents.Requests;

public sealed record ApplyDocumentStyleRequest
{
    public required Guid StyleId { get; init; }
}
