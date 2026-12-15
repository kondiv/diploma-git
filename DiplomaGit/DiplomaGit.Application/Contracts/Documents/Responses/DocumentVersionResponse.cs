namespace DiplomaGit.Application.Contracts.Documents.Responses;

public sealed record DocumentVersionResponse(
    string Id,
    int Number,
    DateTime CreatedAtUtc,
    string AuthorName,
    string Sha256,
    long SizeBytes,
    bool IsCurrent,
    string Message);

public sealed record DocumentHistoryResponse(
    IReadOnlyList<DocumentVersionResponse> Versions,
    bool CanCreate,
    string CurrentSha256);
