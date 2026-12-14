namespace DiplomaGit.Application.Contracts.Documents.Requests;

public sealed record CreateDocumentVersionRequest(
    string Message,
    string ExpectedSha256,
    string? ExpectedHead);
