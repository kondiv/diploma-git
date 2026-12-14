using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Documents;

internal sealed record DocumentContext(Guid CurrentUserId, Document Document, string DisplayName);
