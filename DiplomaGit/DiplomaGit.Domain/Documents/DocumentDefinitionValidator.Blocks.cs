using System.Globalization;
using System.Text.RegularExpressions;

namespace DiplomaGit.Domain.Documents;

public static partial class DocumentDefinitionValidator
{
    private static void ValidateBlockStyles(SemanticBlockStylesDefinition blockStyles)
    {
        if (blockStyles.Styles is null)
            throw new ArgumentException("blockStyles.styles обязателен.");

        // Additional levels are optional in existing schemaVersion 2 profiles.
        var expected = Enum.GetValues<SemanticBlockKind>().Where(kind => kind <= SemanticBlockKind.TitlePage).ToHashSet();
        var actual = new HashSet<SemanticBlockKind>();
        foreach (var style in blockStyles.Styles)
        {
            if (style is null)
                throw new ArgumentException("Стиль семантического блока не может быть null.");
            EnsureEnum(style.Kind, nameof(style.Kind));
            if (!actual.Add(style.Kind))
                throw new ArgumentException($"Стиль блока {style.Kind} задан несколько раз.");

            ValidateParagraph(style.Paragraph, $"blockStyles.{style.Kind}.paragraph");
            ValidateSpecializedBlockStyle(style);
        }

        if (!expected.IsSubsetOf(actual))
        {
            var missing = string.Join(", ", expected.Except(actual));
            throw new ArgumentException($"Не заданы обязательные стили семантических блоков: {missing}.");
        }
    }

    private static void ValidateSpecializedBlockStyle(SemanticBlockStyleDefinition style)
    {
        var listKinds = new[]
        {
            SemanticBlockKind.UnorderedList,
            SemanticBlockKind.LetteredList,
            SemanticBlockKind.NumberedList,
            SemanticBlockKind.BibliographyItem
        };
        var tocKinds = new[]
        {
            SemanticBlockKind.TocEntry1,
            SemanticBlockKind.TocEntry2,
            SemanticBlockKind.TocEntry3,
            SemanticBlockKind.TocEntry4
        };

        if (listKinds.Contains(style.Kind))
            ValidateList(style.List, style.Kind);
        else if (style.List is not null)
            throw new ArgumentException($"Параметры списка несовместимы с блоком {style.Kind}.");

        if (tocKinds.Contains(style.Kind))
            ValidateToc(style.Toc, style.Kind);
        else if (style.Toc is not null)
            throw new ArgumentException($"Параметры содержания несовместимы с блоком {style.Kind}.");

        if (style.Kind == SemanticBlockKind.Figure)
            ValidateObject(style.ObjectLayout);
        else if (style.ObjectLayout is not null)
            throw new ArgumentException($"Параметры объекта несовместимы с блоком {style.Kind}.");

        if (style.Kind is SemanticBlockKind.FigureCaption or SemanticBlockKind.TableCaption)
            ValidateCaption(style.Caption, style.Kind);
        else if (style.Caption is not null)
            throw new ArgumentException($"Параметры подписи несовместимы с блоком {style.Kind}.");

        if (style.Kind == SemanticBlockKind.Table)
            ValidateTable(style.Table);
        else if (style.Table is not null)
            throw new ArgumentException($"Параметры таблицы несовместимы с блоком {style.Kind}.");

        if (style.Kind == SemanticBlockKind.Formula)
            ValidateFormula(style.Formula);
        else if (style.Formula is not null)
            throw new ArgumentException($"Параметры формулы несовместимы с блоком {style.Kind}.");

        if (style.Kind == SemanticBlockKind.Footnote)
            ValidateFootnote(style.Footnote);
        else if (style.Footnote is not null)
            throw new ArgumentException($"Параметры сноски несовместимы с блоком {style.Kind}.");
    }
}
