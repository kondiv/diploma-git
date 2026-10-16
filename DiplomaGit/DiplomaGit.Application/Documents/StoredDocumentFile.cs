namespace DiplomaGit.Application.Documents;

public sealed record StoredDocumentFile(
    byte[] Content,
    string ContentType);
