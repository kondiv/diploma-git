using System.Globalization;
using System.Text.RegularExpressions;

namespace DiplomaGit.Domain.Documents;

public static partial class DocumentDefinitionValidator
{
    private static void ValidateRules(DocumentRulesDefinition rules)
    {
        if (rules.HeadingNumbering is null || rules.ObjectNumbering is null
            || rules.CrossReferences is null || rules.TableOfContents is null
            || rules.Bibliography is null || rules.Appendices is null
            || rules.FormattingControl is null)
        {
            throw new ArgumentException("rules содержит не все обязательные группы правил.");
        }

        if (rules.HeadingNumbering.MaximumDepth is < 1 or > 9)
            throw new ArgumentOutOfRangeException(nameof(rules));
        EnsureTextLength(rules.HeadingNumbering.Separator, nameof(rules.HeadingNumbering.Separator), false, 5);
        EnsureTextLength(rules.HeadingNumbering.NumberSuffix, nameof(rules.HeadingNumbering.NumberSuffix), true, 10);
        ValidateCounter(rules.ObjectNumbering.Figures, nameof(rules.ObjectNumbering.Figures));
        ValidateCounter(rules.ObjectNumbering.Tables, nameof(rules.ObjectNumbering.Tables));
        ValidateCounter(rules.ObjectNumbering.Formulas, nameof(rules.ObjectNumbering.Formulas));

        var toc = rules.TableOfContents;
        if (toc.MinimumHeadingLevel is < 1 or > 9 || toc.MaximumHeadingLevel is < 1 or > 9
            || toc.MinimumHeadingLevel > toc.MaximumHeadingLevel)
            throw new ArgumentException("Диапазон уровней содержания должен находиться от 1 до 9.");

        EnsureText(rules.Bibliography.DescriptionStandard, nameof(rules.Bibliography.DescriptionStandard));
        EnsureText(rules.Bibliography.CitationStandard, nameof(rules.Bibliography.CitationStandard));
        EnsureEnum(rules.Bibliography.Ordering, nameof(rules.Bibliography.Ordering));
        if (!rules.Bibliography.CitationTemplate.Contains("{number}", StringComparison.Ordinal))
            throw new ArgumentException("Шаблон библиографической ссылки должен содержать {number}.");
        EnsureText(rules.Appendices.DesignationSequence, nameof(rules.Appendices.DesignationSequence));
        if (rules.Appendices.DesignationSequence.Distinct().Count() != rules.Appendices.DesignationSequence.Length)
            throw new ArgumentException("Обозначения приложений не должны повторяться.");
        EnsureEnum(rules.FormattingControl.ManualFormatting, nameof(rules.FormattingControl.ManualFormatting));
    }

    private static void ValidateCounter(CounterDefinition? counter, string name)
    {
        if (counter is null)
            throw new ArgumentException("Настройка счётчика обязательна.", name);
        EnsureEnum(counter.Scope, name);
        if (counter.StartAt is < 1 or > 999999)
            throw new ArgumentOutOfRangeException(name, "Начало счётчика должно быть от 1 до 999999.");
        EnsureTextLength(counter.Separator, name, allowEmpty: true, maximum: 5);
    }
}
