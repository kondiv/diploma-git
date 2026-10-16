using System.Text.RegularExpressions;

namespace DiplomaGit.Domain.Documents;

public static partial class DocumentDefinitionValidator
{
    public static void Validate(DocumentStyleDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.SchemaVersion != 1)
            throw new ArgumentException("Поддерживается только версия схемы стиля 1.", nameof(definition));
        if (definition.Page is null
            || definition.Body is null
            || definition.Heading1 is null
            || definition.Heading2 is null)
        {
            throw new ArgumentException(
                "Стиль должен содержать page, body, heading1 и heading2.",
                nameof(definition));
        }

        ValidateMargin(definition.Page.MarginLeftMm, nameof(definition.Page.MarginLeftMm));
        ValidateMargin(definition.Page.MarginRightMm, nameof(definition.Page.MarginRightMm));
        ValidateMargin(definition.Page.MarginTopMm, nameof(definition.Page.MarginTopMm));
        ValidateMargin(definition.Page.MarginBottomMm, nameof(definition.Page.MarginBottomMm));
        ValidateParagraph(definition.Body, nameof(definition.Body));
        ValidateParagraph(definition.Heading1, nameof(definition.Heading1));
        ValidateParagraph(definition.Heading2, nameof(definition.Heading2));
    }

    public static void Validate(DocumentStructureDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.SchemaVersion != 1)
            throw new ArgumentException("Поддерживается только версия схемы структуры 1.", nameof(definition));
        if (definition.Sections is null || definition.Sections.Count == 0)
            throw new ArgumentException("Структура должна содержать хотя бы один раздел.", nameof(definition));

        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var section in Flatten(definition.Sections))
        {
            if (section is null)
                throw new ArgumentException("Раздел структуры не может быть null.", nameof(definition));
            if (string.IsNullOrWhiteSpace(section.Key) || !SectionKeyRegex().IsMatch(section.Key))
                throw new ArgumentException("Ключ раздела должен иметь kebab-case формат.", nameof(definition));
            if (!keys.Add(section.Key))
                throw new ArgumentException($"Ключ раздела '{section.Key}' повторяется.", nameof(definition));
            if (string.IsNullOrWhiteSpace(section.Title))
                throw new ArgumentException("Название раздела обязательно.", nameof(definition));
            if (section.Children is null)
                throw new ArgumentException("Коллекция дочерних разделов обязательна.", nameof(definition));
        }
    }

    private static void ValidateParagraph(ParagraphStyleDefinition style, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(style.FontFamily, name);
        if (style.FontSizePt is < 6 or > 72)
            throw new ArgumentOutOfRangeException(name, "Размер шрифта должен быть от 6 до 72 pt.");
        if (!ColorRegex().IsMatch(style.Color))
            throw new ArgumentException("Цвет должен иметь формат #RRGGBB.", name);
        if (style.LineSpacing is < 1 or > 3)
            throw new ArgumentOutOfRangeException(name, "Межстрочный интервал должен быть от 1 до 3.");

        ValidateIndent(style.FirstLineIndentMm, name);
        ValidateIndent(style.LeftIndentMm, name);
        ValidateIndent(style.RightIndentMm, name);
        ValidateMargin(style.SpaceBeforeMm, name);
        ValidateMargin(style.SpaceAfterMm, name);
    }

    private static void ValidateMargin(decimal value, string name)
    {
        if (value is < 0 or > 100)
            throw new ArgumentOutOfRangeException(name, "Размер должен быть от 0 до 100 мм.");
    }

    private static void ValidateIndent(decimal value, string name)
    {
        if (value is < -50 or > 100)
            throw new ArgumentOutOfRangeException(name, "Отступ должен быть от -50 до 100 мм.");
    }

    private static IEnumerable<DocumentSectionDefinition> Flatten(
        IEnumerable<DocumentSectionDefinition> sections)
    {
        foreach (var section in sections)
        {
            yield return section;
            foreach (var child in Flatten(section.Children))
                yield return child;
        }
    }

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$", RegexOptions.CultureInvariant)]
    private static partial Regex ColorRegex();

    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SectionKeyRegex();
}
