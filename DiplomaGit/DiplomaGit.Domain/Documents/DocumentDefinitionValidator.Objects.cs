using System.Globalization;
using System.Text.RegularExpressions;

namespace DiplomaGit.Domain.Documents;

public static partial class DocumentDefinitionValidator
{
    private static void ValidateList(ListLayoutDefinition? list, SemanticBlockKind kind)
    {
        if (list is null)
            throw new ArgumentException($"Блок {kind} должен содержать параметры списка.");
        EnsureEnum(list.NumberFormat, nameof(list.NumberFormat));
        EnsureText(list.Marker, nameof(list.Marker));
        if (list.Level is < 1 or > 9)
            throw new ArgumentOutOfRangeException(nameof(list), "Уровень списка должен быть от 1 до 9.");
        ValidateNonNegativeMillimeters(list.LeftIndentMm, nameof(list.LeftIndentMm), 100);
        ValidateNonNegativeMillimeters(list.LevelIndentStepMm, nameof(list.LevelIndentStepMm), 100);
        ValidateNonNegativeMillimeters(list.HangingIndentMm, nameof(list.HangingIndentMm), 100);
        if (list.HangingIndentMm > list.LeftIndentMm)
            throw new ArgumentException("Висячий отступ списка не может превышать левый отступ.");
        if (list.NumberFormat == ListNumberFormat.Bullet && !BulletRegex().IsMatch(list.Marker))
            throw new ArgumentException("Маркер списка должен быть одним видимым знаком, не буквой и не цифрой.");
        if (list.NumberFormat != ListNumberFormat.Bullet && !list.Marker.Contains("%1", StringComparison.Ordinal))
            throw new ArgumentException("Шаблон нумерованного списка должен содержать %1.");
    }

    private static void ValidateToc(TocEntryLayoutDefinition? toc, SemanticBlockKind kind)
    {
        if (toc is null)
            throw new ArgumentException($"Блок {kind} должен содержать параметры содержания.");
        EnsureEnum(toc.Leader, nameof(toc.Leader));
        ValidateNonNegativeMillimeters(toc.RightTabStopMm, nameof(toc.RightTabStopMm), 300);
    }

    private static void ValidateObject(ObjectLayoutDefinition? value)
    {
        if (value is null)
            throw new ArgumentException("Блок Figure должен содержать параметры объекта.");
        EnsureEnum(value.Alignment, nameof(value.Alignment));
        if (value.MaxWidthPercent is <= 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(value), "Ширина объекта должна быть от 0 до 100 процентов.");
    }

    private static void ValidateCaption(CaptionLayoutDefinition? caption, SemanticBlockKind kind)
    {
        if (caption is null)
            throw new ArgumentException($"Блок {kind} должен содержать параметры подписи.");
        EnsureEnum(caption.Position, nameof(caption.Position));
        EnsureText(caption.Label, nameof(caption.Label));
        EnsureTextLength(caption.Separator, nameof(caption.Separator), allowEmpty: false, maximum: 10);
        EnsureTextLength(caption.EndPunctuation, nameof(caption.EndPunctuation), allowEmpty: true, maximum: 5);
        ValidateCounter(caption.Numbering, nameof(caption.Numbering));
    }

    private static void ValidateTable(TableLayoutDefinition? table)
    {
        if (table is null)
            throw new ArgumentException("Блок Table должен содержать параметры таблицы.");
        if (table.BorderWidthPt is < 0 or > 12)
            throw new ArgumentOutOfRangeException(nameof(table), "Толщина границы должна быть от 0 до 12 pt.");
        ValidateColor(table.BorderColor, nameof(table.BorderColor));
        ValidateNonNegativeMillimeters(table.CellPaddingMm, nameof(table.CellPaddingMm), 20);
        EnsureEnum(table.WidthMode, nameof(table.WidthMode));
        if (table.WidthPercent is <= 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(table), "Ширина таблицы должна быть от 0 до 100 процентов.");
    }

    private static void ValidateFormula(FormulaLayoutDefinition? formula)
    {
        if (formula is null)
            throw new ArgumentException("Блок Formula должен содержать параметры формулы.");
        EnsureEnum(formula.FormulaAlignment, nameof(formula.FormulaAlignment));
        EnsureEnum(formula.NumberAlignment, nameof(formula.NumberAlignment));
        if (!formula.NumberTemplate.Contains("{number}", StringComparison.Ordinal))
            throw new ArgumentException("Шаблон номера формулы должен содержать {number}.");
        ValidateCounter(formula.Numbering, nameof(formula.Numbering));
        if (formula.BlankLinesBefore is < 0 or > 10 || formula.BlankLinesAfter is < 0 or > 10)
            throw new ArgumentOutOfRangeException(nameof(formula), "Число пустых строк должно быть от 0 до 10.");
    }

    private static void ValidateFootnote(FootnoteLayoutDefinition? footnote)
    {
        if (footnote is null)
            throw new ArgumentException("Блок Footnote должен содержать параметры сноски.");
        EnsureEnum(footnote.MarkerFormat, nameof(footnote.MarkerFormat));
        ValidateNonNegativeMillimeters(footnote.SeparatorWidthMm, nameof(footnote.SeparatorWidthMm), 100);
        if (footnote.SeparatorThicknessPt is <= 0 or > 12)
            throw new ArgumentOutOfRangeException(nameof(footnote), "Толщина разделителя должна быть больше 0 и не больше 12 pt.");
    }
}
