// Проверяет допустимые параметры абзаца, шрифтов, отступов и связанных настроек оформления.
using System.Globalization;
using System.Text.RegularExpressions;

namespace DiplomaGit.Domain.Documents;

public static partial class DocumentDefinitionValidator
{
    public static void ValidateParagraph(ParagraphStyleDefinition? style, string name)
    {
        if (style is null)
            throw new ArgumentException("Стиль абзаца обязателен.", name);
        EnsureText(style.FontFamily, name);
        if (style.FontSizePt is < 6 or > 72)
            throw new ArgumentOutOfRangeException(name, "Размер шрифта должен быть от 6 до 72 pt.");
        ValidateColor(style.Color, name);
        EnsureEnum(style.TextTransform, name);
        EnsureEnum(style.Alignment, name);
        if (style.CharacterSpacingPt is < -5 or > 20)
            throw new ArgumentOutOfRangeException(name, "Межзнаковый интервал должен быть от -5 до 20 pt.");
        if (style.CharacterScalePercent is < 50 or > 200)
            throw new ArgumentOutOfRangeException(name, "Масштаб символов должен быть от 50 до 200 процентов.");
        ValidateLineSpacing(style.LineSpacing, name);
        ValidateSignedMillimeters(style.FirstLineIndentMm, name, -50, 100);
        ValidateSignedMillimeters(style.LeftIndentMm, name, -50, 100);
        ValidateSignedMillimeters(style.RightIndentMm, name, -50, 100);
        ValidateNonNegativeMillimeters(style.SpaceBeforeMm, name, 100);
        ValidateNonNegativeMillimeters(style.SpaceAfterMm, name, 100);
        ValidateAdvanced(style.Advanced);
    }

    private static void ValidateAdvanced(AdvancedParagraphDefinition? value)
    {
        if (value is null || value.Borders is null || value.Tabs is null)
            throw new ArgumentException("advanced, borders и tabs обязательны.");
        EnsureEnum(value.UnderlinePattern, nameof(value.UnderlinePattern));
        EnsureEnum(value.ScriptPosition, nameof(value.ScriptPosition));
        ValidateColor(value.UnderlineColor, nameof(value.UnderlineColor));
        if (value.HighlightColor is not null) ValidateColor(value.HighlightColor, nameof(value.HighlightColor));
        if (value.ShadingColor is not null) ValidateColor(value.ShadingColor, nameof(value.ShadingColor));
        if (value.PositionPt is < -1584 or > 1584 || value.KerningPt is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(value), "Неверное смещение или кернинг в pt.");
        ValidateNonNegativeMillimeters(value.DefaultTabStopMm, nameof(value.DefaultTabStopMm), 100);
        if (value.DefaultTabStopMm < 1 || value.Tabs.Count > 64)
            throw new ArgumentException("Шаг табуляции должен быть от 1 до 100 мм, допускается до 64 позиций.");
        var positions = new HashSet<decimal>();
        foreach (var tab in value.Tabs)
        {
            if (tab is null) throw new ArgumentException("Позиция табуляции не может быть null.");
            ValidateNonNegativeMillimeters(tab.PositionMm, nameof(tab.PositionMm), 420);
            EnsureEnum(tab.Alignment, nameof(tab.Alignment));
            EnsureEnum(tab.Leader, nameof(tab.Leader));
            if (!positions.Add(tab.PositionMm)) throw new ArgumentException("Позиции табуляции повторяются.");
        }
        EnsureEnum(value.Borders.Pattern, nameof(value.Borders.Pattern));
        ValidateColor(value.Borders.Color, nameof(value.Borders.Color));
        if (value.Borders.WidthPt is <= 0 or > 12 || value.Borders.DistancePt is < 0 or > 31)
            throw new ArgumentOutOfRangeException(nameof(value), "Граница: толщина (0;12] pt, расстояние 0–31 pt.");
    }

    private static void ValidateLineSpacing(LineSpacingDefinition? spacing, string name)
    {
        if (spacing is null)
            throw new ArgumentException("Межстрочный интервал обязателен.", name);
        EnsureEnum(spacing.Mode, name);
        EnsureEnum(spacing.Unit, name);
        var expectedUnit = spacing.Mode == LineSpacingMode.Multiple
            ? MeasurementUnit.Multiplier
            : MeasurementUnit.Point;
        if (spacing.Unit != expectedUnit)
            throw new ArgumentException($"Режим {spacing.Mode} требует единицу {expectedUnit}.", name);
        if (spacing.Mode == LineSpacingMode.Multiple && spacing.Value is < 1 or > 3)
            throw new ArgumentOutOfRangeException(name, "Множитель межстрочного интервала должен быть от 1 до 3.");
        if (spacing.Mode != LineSpacingMode.Multiple && spacing.Value is < 6 or > 144)
            throw new ArgumentOutOfRangeException(name, "Точный или минимальный интервал должен быть от 6 до 144 pt.");
    }
}
