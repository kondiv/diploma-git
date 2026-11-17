// Задаёт ограничения размера и структуры загружаемого DOCX.
namespace DiplomaGit.Application.Documents;

public static class DocumentImportLimits
{
    public const long MaxExpandedBytes = 128L * 1024 * 1024;
    public const int MaxEntries = 4096;
}
