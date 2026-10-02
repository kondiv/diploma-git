using DiplomaGit.Application.Contracts.Documents.Models;
using ErrorOr;

namespace DiplomaGit.Application.Documents;

public interface IDocumentContentCodec
{
    ErrorOr<byte[]> Write(DocumentContent content);

    ErrorOr<DocumentContent> Read(byte[] content);
}
