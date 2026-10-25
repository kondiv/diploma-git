using System.Globalization;
using System.Text.RegularExpressions;

namespace DiplomaGit.Domain.Documents;

public static partial class DocumentDefinitionValidator
{
    private const int MaximumTextLength = 250;

    public static void Validate(DocumentStyleDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.SchemaVersion != DocumentStyleDefinition.CurrentSchemaVersion)
        {
            throw new ArgumentException(
                $"Поддерживается только версия схемы стиля {DocumentStyleDefinition.CurrentSchemaVersion}.",
                nameof(definition));
        }

        if (definition.Layout is null || definition.BlockStyles is null || definition.Rules is null)
            throw new ArgumentException("Стиль должен содержать layout, blockStyles и rules.", nameof(definition));

        ValidateLayout(definition.Layout);
        ValidateBlockStyles(definition.BlockStyles);
        ValidateRules(definition.Rules);
        ValidateSectionOverrides(definition.SectionOverrides);
        if (definition.InlineStyles is null)
            throw new ArgumentException("inlineStyles обязателен.");
        ValidateColor(definition.InlineStyles.HyperlinkColor, "hyperlinkColor");

        if (definition.LegacyConfiguration is { } legacy
            && legacy.ValueKind != System.Text.Json.JsonValueKind.Object)
        {
            throw new ArgumentException("legacyConfiguration должен быть JSON-объектом.", nameof(definition));
        }
    }

    public static void Validate(DocumentStructureDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.SchemaVersion != 1)
            throw new ArgumentException("Поддерживается только версия схемы структуры 1.", nameof(definition));
        if (definition.Sections is null || definition.Sections.Count == 0)
            throw new ArgumentException("Структура должна содержать хотя бы один раздел.", nameof(definition));

        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var total = 0;
        var contents = 0;
        foreach (var section in Flatten(definition.Sections))
        {
            if (section is null)
                throw new ArgumentException("Раздел структуры не может быть null.", nameof(definition));
            EnsureEnum(section.Kind, nameof(section.Kind));
            if (++total > 200) throw new ArgumentException("Шаблон может содержать не более 200 разделов.");
            if (section.Kind == DocumentSectionKind.TableOfContents && ++contents > 1)
                throw new ArgumentException("В шаблоне может быть одно содержание.");
            if (section.HeadingLevel is < 1 or > 9 || section.HeadingLevel.HasValue && section.Kind != DocumentSectionKind.Chapter)
                throw new ArgumentException("Уровень 1–9 задаётся только для заголовков главы.");
            if (string.IsNullOrWhiteSpace(section.Key) || !SectionKeyRegex().IsMatch(section.Key))
                throw new ArgumentException("Ключ раздела должен иметь kebab-case формат.", nameof(definition));
            if (!keys.Add(section.Key))
                throw new ArgumentException($"Ключ раздела '{section.Key}' повторяется.", nameof(definition));
            EnsureText(section.Title, nameof(section.Title));
            if (section.Children is null)
                throw new ArgumentException("Коллекция дочерних разделов обязательна.", nameof(definition));
        }
    }

    private static void ValidateColor(string value, string name)
    {
        if (!ColorRegex().IsMatch(value))
            throw new ArgumentException("Цвет должен иметь формат #RRGGBB.", name);
    }

    private static void EnsureText(string value, string name) =>
        EnsureTextLength(value, name, allowEmpty: false);

    private static void EnsureTextLength(string? value, string name, bool allowEmpty, int maximum = MaximumTextLength)
    {
        if (value is null || (!allowEmpty && string.IsNullOrWhiteSpace(value)) || value.Length > maximum)
            throw new ArgumentException($"Строка должна содержать не более {maximum} символов.", name);
    }

    private static void EnsureOptionalTextLength(string? value, string name)
    {
        if (value is not null)
            EnsureTextLength(value, name, allowEmpty: true);
    }

    private static void EnsureEnum<T>(T value, string name) where T : struct, Enum
    {
        if (!Enum.IsDefined(value))
            throw new ArgumentOutOfRangeException(name, value, "Неизвестное значение перечисления.");
    }

    private static void ValidateNonNegativeMillimeters(decimal value, string name, decimal maximum)
    {
        if (value < 0 || value > maximum)
            throw new ArgumentOutOfRangeException(name, $"Значение должно быть от 0 до {maximum.ToString(CultureInfo.InvariantCulture)} мм.");
    }

    private static void ValidateSignedMillimeters(decimal value, string name, decimal minimum, decimal maximum)
    {
        if (value < minimum || value > maximum)
            throw new ArgumentOutOfRangeException(name, $"Значение должно быть от {minimum} до {maximum} мм.");
    }

    private static void ValidateOptionalMillimeters(decimal? value, string name, decimal maximum)
    {
        if (value is { } actual)
            ValidateNonNegativeMillimeters(actual, name, maximum);
    }

    private static void ValidateOptionalSignedMillimeters(decimal? value, string name, decimal minimum, decimal maximum)
    {
        if (value is { } actual)
            ValidateSignedMillimeters(actual, name, minimum, maximum);
    }

    private static IEnumerable<DocumentSectionDefinition> Flatten(IEnumerable<DocumentSectionDefinition> sections)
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

    [GeneratedRegex("^[A-Za-z]{2,8}(?:-[A-Za-z0-9]{1,8})*$", RegexOptions.CultureInvariant)]
    private static partial Regex LanguageTagRegex();

    [GeneratedRegex("^[^\\p{L}\\p{N}\\s]$", RegexOptions.CultureInvariant)]
    private static partial Regex BulletRegex();
}
