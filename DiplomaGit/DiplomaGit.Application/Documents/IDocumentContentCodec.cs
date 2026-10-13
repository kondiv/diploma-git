using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;
using ErrorOr;

namespace DiplomaGit.Application.Documents;

public interface IDocumentContentCodec
{
    ErrorOr<byte[]> Write(
        DocumentContent content,
        DocumentStyleDefinition? style = null);

    ErrorOr<DocumentContent> Read(byte[] content);
}
