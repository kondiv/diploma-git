using DiplomaGit.Application.Contracts.Documents.Models;

namespace DiplomaGit.Application.Documents;

public static class DocumentPreviewContent
{
    private static readonly string[] Header = ["Подход", "Оценка"];
    private static readonly string[] Classic = ["Классический", "Высокая"];
    private static readonly string[] Heuristic = ["Эвристический", "Средняя"];

    public static DocumentContent Create() => DocumentBlockIdentity.Ensure(new DocumentContent
    {
        Blocks = [
            Text(DocumentBlockType.StructuralHeading, "Введение"),
            Text(DocumentBlockType.Paragraph, "Пример обычного текста. Здесь видны шрифт, начертание, цвет, отступы, межстрочный интервал и выравнивание абзаца."),
            Text(DocumentBlockType.Heading1, "Анализ предметной области"),
            Text(DocumentBlockType.Heading2, "Постановка задачи"),
            Text(DocumentBlockType.NumberedList, "анализ существующих решений;") with { ListId = "preview-list", ListLevel = 1 },
            Text(DocumentBlockType.NumberedList, "разработка алгоритма.") with { ListId = "preview-list", ListLevel = 1 },
            Text(DocumentBlockType.UnorderedList, "первый пункт перечисления;"),
            Text(DocumentBlockType.UnorderedList, "второй пункт перечисления."),
            new DocumentBlock { Type = DocumentBlockType.Table, Text = "", Caption = "Сравнение подходов",
                Table = new DocumentTable { Rows = [Header, Classic, Heuristic] } },
            Text(DocumentBlockType.Footnote, "Текст сноски."),
            Text(DocumentBlockType.StructuralHeading, "Список использованных источников"),
            Text(DocumentBlockType.BibliographyItem, "ГОСТ 7.32-2017. Отчёт о научно-исследовательской работе.")
        ]
    });
    private static DocumentBlock Text(DocumentBlockType type, string text) => new() { Type = type, Text = text };
}
