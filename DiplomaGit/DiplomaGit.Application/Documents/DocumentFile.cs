namespace DiplomaGit.Application.Documents;

public sealed record DocumentFile(
    byte[] Content,
    string ContentType,
    string FileName);
