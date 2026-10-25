using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Groups;
using ErrorOr;
using System.Security.Cryptography;
using System.Text;

namespace DiplomaGit.Application.Documents;

public sealed partial class DocumentService
{
    private async Task<ErrorOr<DocumentContent>> ReadContentAsync(
        Document document,
        CancellationToken cancellationToken)
    {
        if (document.StorageKey is null)
            return new DocumentContent();

        var storedFile = await documentFileStorage.DownloadAsync(
            document.StorageKey,
            cancellationToken);
        return storedFile.IsError
            ? storedFile.Errors
            : documentContentCodec.Read(storedFile.Value.Content);
    }

    private static string CreateStorageKey(Guid documentId) =>
        $"documents/{documentId:N}/{Guid.CreateVersion7():N}.docx";

    private static string CreateDownloadFileName(string title)
    {
        var invalidCharacters = Path.GetInvalidFileNameChars();
        var safeTitle = new string(title
            .Select(character => invalidCharacters.Contains(character) ? '_' : character)
            .ToArray());
        return $"{safeTitle}.docx";
    }
}
