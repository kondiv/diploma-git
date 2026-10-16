namespace DiplomaGit.Domain.Documents;

public static class DocumentConstraints
{
    public const int TitleMaxLength = 200;
    public const int DefinitionNameMaxLength = 200;
    public const int StorageKeyMaxBytes = 1024;
    public const int ContentMaxBlocks = 2_000;
    public const int ContentBlockMaxLength = 100_000;
    public const int ContentMaxCharacters = 2_000_000;
}
