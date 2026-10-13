using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Documents;

public sealed record CreateDocumentShareLinkResult(
    Guid Id,
    Guid DocumentId,
    DocumentAccessLevel Permission,
    string Token,
    DateTime ExpiresAtUtc);
