// Передаёт подготовленный DOCX и извлечённый профиль из кодека в сервис импорта.
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Documents;

public sealed record ImportedDocument(byte[] Content)
{
    public DocumentStyleDefinition Definition { get; init; } = DocumentStyleDefinition.Gost7322017();
    public bool IsNative
    {
        get; init;
    }
}
