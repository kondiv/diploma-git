namespace DiplomaGit.Application.Contracts.Documents.Requests;

public sealed record CreateDocumentRequest
{
    public required string Title { get; init; }
    public Guid? StyleId { get; init; }
    public Guid? TemplateId { get; init; }
}
