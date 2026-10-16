namespace DiplomaGit.Domain.Documents;

public sealed record DocumentStructureDefinition
{
    public int SchemaVersion { get; init; } = 1;

    public IReadOnlyCollection<DocumentSectionDefinition> Sections { get; init; } = [];

    public static DocumentStructureDefinition AcademicWork() => new()
    {
        Sections =
        [
            Section("title-page", "Титульный лист", DocumentSectionKind.TitlePage),
            Section("table-of-contents", "Содержание", DocumentSectionKind.TableOfContents),
            Section("introduction", "Введение", DocumentSectionKind.Structural),
            Section("theoretical-part", "Теоретическая часть", DocumentSectionKind.Chapter),
            Section("practical-part", "Практическая часть", DocumentSectionKind.Chapter),
            Section("conclusion", "Заключение", DocumentSectionKind.Structural),
            Section("bibliography", "Список использованных источников", DocumentSectionKind.Bibliography),
            new DocumentSectionDefinition
            {
                Key = "appendix",
                Title = "Приложение",
                Kind = DocumentSectionKind.Appendix,
                Required = false,
                Repeatable = true
            }
        ]
    };

    private static DocumentSectionDefinition Section(
        string key,
        string title,
        DocumentSectionKind kind) => new()
        {
            Key = key,
            Title = title,
            Kind = kind,
            Required = true
        };
}

public sealed record DocumentSectionDefinition
{
    public required string Key { get; init; }
    public required string Title { get; init; }
    public DocumentSectionKind Kind { get; init; }
    public bool Required { get; init; }
    public bool Repeatable { get; init; }
    public IReadOnlyCollection<DocumentSectionDefinition> Children { get; init; } = [];
}

public enum DocumentSectionKind
{
    TitlePage,
    TableOfContents,
    Structural,
    Chapter,
    Bibliography,
    Appendix
}
