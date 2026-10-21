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

    private static void ValidateLayout(DocumentLayoutDefinition layout)
    {
        if (layout.Page is null || layout.HeaderFooter is null || layout.PageNumbering is null)
            throw new ArgumentException("layout должен содержать page, headerFooter и pageNumbering.");

        EnsureEnum(layout.PrintMode, nameof(layout.PrintMode));
        if (!LanguageTagRegex().IsMatch(layout.DefaultLanguageTag))
            throw new ArgumentException("defaultLanguageTag должен иметь формат BCP 47, например ru-RU.");

        ValidatePage(layout.Page);
        ValidateHeaderFooter(layout.HeaderFooter);
        ValidatePageNumbering(layout.PageNumbering);
    }

    private static void ValidatePage(PageLayoutDefinition page)
    {
        EnsureEnum(page.Size, nameof(page.Size));
        EnsureEnum(page.Orientation, nameof(page.Orientation));
        EnsureEnum(page.VerticalAlignment, nameof(page.VerticalAlignment));
        if (page.Columns is null)
            throw new ArgumentException("page.columns обязателен.");

        ValidateNonNegativeMillimeters(page.MarginLeftMm, nameof(page.MarginLeftMm), 100);
        ValidateNonNegativeMillimeters(page.MarginRightMm, nameof(page.MarginRightMm), 100);
        ValidateNonNegativeMillimeters(page.MarginTopMm, nameof(page.MarginTopMm), 100);
        ValidateNonNegativeMillimeters(page.MarginBottomMm, nameof(page.MarginBottomMm), 100);
        ValidateNonNegativeMillimeters(page.GutterMm, nameof(page.GutterMm), 50);

        var (width, height) = page.Size switch
        {
            PageSize.A3 => (297m, 420m),
            _ => (210m, 297m)
        };
        if (page.Orientation == PageOrientation.Landscape)
            (width, height) = (height, width);

        if (page.MarginLeftMm + page.MarginRightMm + page.GutterMm >= width)
            throw new ArgumentException("Сумма горизонтальных полей и переплёта должна быть меньше ширины страницы.");
        if (page.MarginTopMm + page.MarginBottomMm >= height)
            throw new ArgumentException("Сумма вертикальных полей должна быть меньше высоты страницы.");
        if (page.Columns.Count is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(page), "Допустимо от 1 до 12 колонок.");
        ValidateNonNegativeMillimeters(page.Columns.SpacingMm, nameof(page.Columns.SpacingMm), 100);
        if ((page.Columns.Count - 1) * page.Columns.SpacingMm >= width - page.MarginLeftMm - page.MarginRightMm)
            throw new ArgumentException("Интервалы между колонками не помещаются в рабочую ширину страницы.");
    }

    private static void ValidateHeaderFooter(HeaderFooterDefinition headerFooter)
    {
        ValidateNonNegativeMillimeters(headerFooter.HeaderDistanceMm, nameof(headerFooter.HeaderDistanceMm), 100);
        ValidateNonNegativeMillimeters(headerFooter.FooterDistanceMm, nameof(headerFooter.FooterDistanceMm), 100);
        ValidateHeaderFooterContent(headerFooter.Header, nameof(headerFooter.Header));
        ValidateHeaderFooterContent(headerFooter.Footer, nameof(headerFooter.Footer));
        if (headerFooter.FirstPageHeader is not null) ValidateHeaderFooterContent(headerFooter.FirstPageHeader, nameof(headerFooter.FirstPageHeader));
        if (headerFooter.FirstPageFooter is not null) ValidateHeaderFooterContent(headerFooter.FirstPageFooter, nameof(headerFooter.FirstPageFooter));
        if (headerFooter.EvenPageHeader is not null) ValidateHeaderFooterContent(headerFooter.EvenPageHeader, nameof(headerFooter.EvenPageHeader));
        if (headerFooter.EvenPageFooter is not null) ValidateHeaderFooterContent(headerFooter.EvenPageFooter, nameof(headerFooter.EvenPageFooter));
    }

    private static void ValidateHeaderFooterContent(HeaderFooterContentDefinition? content, string name)
    {
        if (content is null)
            throw new ArgumentException("Настройка колонтитула обязательна.", name);
        EnsureTextLength(content.Text, name, allowEmpty: true);
        EnsureEnum(content.Alignment, name);
        ValidateParagraph(content.Paragraph, name);
    }

    private static void ValidatePageNumbering(PageNumberingDefinition numbering)
    {
        EnsureEnum(numbering.Format, nameof(numbering.Format));
        EnsureEnum(numbering.Position, nameof(numbering.Position));
        if (numbering.FirstNumberedPage is < 1 or > 6767)
            throw new ArgumentException("Первая нумеруемая страница должна быть от 1 до 999999.");
        if (numbering.StartAt is < 1 or > 6767)
            throw new ArgumentOutOfRangeException(nameof(numbering), "Начальный номер страницы должен быть от 1 до 999999.");
        EnsureTextLength(numbering.Prefix, nameof(numbering.Prefix), allowEmpty: true, maximum: 20);
        EnsureTextLength(numbering.Suffix, nameof(numbering.Suffix), allowEmpty: true, maximum: 20);
    }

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

    private static void ValidateParagraph(ParagraphStyleDefinition? style, string name)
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

    private static void ValidateList(ListLayoutDefinition? list, SemanticBlockKind kind)
    {
        if (list is null)
            throw new ArgumentException($"Блок {kind} должен содержать параметры списка.");
        EnsureEnum(list.NumberFormat, nameof(list.NumberFormat));
        EnsureText(list.Marker, nameof(list.Marker));
        if (list.Level is < 1 or > 9)
            throw new ArgumentOutOfRangeException(nameof(list), "Уровень списка должен быть от 1 до 9.");
        ValidateNonNegativeMillimeters(list.LeftIndentMm, nameof(list.LeftIndentMm), 100);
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

    private static void ValidateSectionOverrides(IReadOnlyCollection<SectionStyleOverrideDefinition>? overrides)
    {
        if (overrides is null)
            throw new ArgumentException("sectionOverrides обязателен.");
        var kinds = new HashSet<DocumentSectionKind>();
        foreach (var section in overrides)
        {
            if (section is null)
                throw new ArgumentException("Переопределение раздела не может быть null.");
            EnsureEnum(section.SectionKind, nameof(section.SectionKind));
            if (!kinds.Add(section.SectionKind))
                throw new ArgumentException($"Переопределение раздела {section.SectionKind} задано несколько раз.");
            ValidatePageOverride(section.Page);
            ValidateHeaderFooterOverride(section.HeaderFooter);
            ValidatePageNumberingOverride(section.PageNumbering);
            if (section.DefaultHeadingBlock is { } heading)
                EnsureEnum(heading, nameof(section.DefaultHeadingBlock));

            var blockKinds = new HashSet<SemanticBlockKind>();
            foreach (var block in section.BlockStyles ?? throw new ArgumentException("sectionOverride.blockStyles обязателен."))
            {
                EnsureEnum(block.Kind, nameof(block.Kind));
                if (!blockKinds.Add(block.Kind))
                    throw new ArgumentException($"Стиль блока {block.Kind} повторяется в разделе {section.SectionKind}.");
                ValidateParagraphOverride(block.Paragraph, $"sectionOverrides.{section.SectionKind}.{block.Kind}");
            }
        }
    }

    private static void ValidatePageOverride(PageLayoutOverrideDefinition? page)
    {
        if (page is null)
            return;
        if (page.Size is { } size) EnsureEnum(size, nameof(page.Size));
        if (page.Orientation is { } orientation) EnsureEnum(orientation, nameof(page.Orientation));
        if (page.VerticalAlignment is { } vertical) EnsureEnum(vertical, nameof(page.VerticalAlignment));
        ValidateOptionalMillimeters(page.MarginLeftMm, nameof(page.MarginLeftMm), 100);
        ValidateOptionalMillimeters(page.MarginRightMm, nameof(page.MarginRightMm), 100);
        ValidateOptionalMillimeters(page.MarginTopMm, nameof(page.MarginTopMm), 100);
        ValidateOptionalMillimeters(page.MarginBottomMm, nameof(page.MarginBottomMm), 100);
        ValidateOptionalMillimeters(page.GutterMm, nameof(page.GutterMm), 50);
    }

    private static void ValidateHeaderFooterOverride(HeaderFooterOverrideDefinition? value)
    {
        if (value is null)
            return;
        EnsureOptionalTextLength(value.HeaderText, nameof(value.HeaderText));
        EnsureOptionalTextLength(value.FooterText, nameof(value.FooterText));
        ValidateOptionalMillimeters(value.HeaderDistanceMm, nameof(value.HeaderDistanceMm), 100);
        ValidateOptionalMillimeters(value.FooterDistanceMm, nameof(value.FooterDistanceMm), 100);
    }

    private static void ValidatePageNumberingOverride(PageNumberingOverrideDefinition? value)
    {
        if (value is null)
            return;
        if (value.FirstNumberedPage is < 1 or > 999999)
            throw new ArgumentException("Первая нумеруемая страница должна быть от 1 до 999999.");
        if (value.StartAt is < 1 or > 999999)
            throw new ArgumentOutOfRangeException(nameof(value));
        if (value.Format is { } format) EnsureEnum(format, nameof(value.Format));
        if (value.Position is { } position) EnsureEnum(position, nameof(value.Position));
    }

    private static void ValidateParagraphOverride(ParagraphStyleOverrideDefinition? style, string name)
    {
        if (style is null)
            throw new ArgumentException("Переопределение абзаца обязательно.", name);
        if (style.FontFamily is not null) EnsureText(style.FontFamily, name);
        if (style.FontSizePt is < 6 or > 72) throw new ArgumentOutOfRangeException(name);
        if (style.Color is not null) ValidateColor(style.Color, name);
        if (style.TextTransform is { } transform) EnsureEnum(transform, name);
        if (style.Alignment is { } alignment) EnsureEnum(alignment, name);
        if (style.CharacterSpacingPt is < -5 or > 20) throw new ArgumentOutOfRangeException(name);
        if (style.CharacterScalePercent is < 50 or > 200) throw new ArgumentOutOfRangeException(name);
        if (style.LineSpacing is not null) ValidateLineSpacing(style.LineSpacing, name);
        if (style.Advanced is not null) ValidateAdvanced(style.Advanced);
        ValidateOptionalSignedMillimeters(style.FirstLineIndentMm, name, -50, 100);
        ValidateOptionalSignedMillimeters(style.LeftIndentMm, name, -50, 100);
        ValidateOptionalSignedMillimeters(style.RightIndentMm, name, -50, 100);
        ValidateOptionalMillimeters(style.SpaceBeforeMm, name, 100);
        ValidateOptionalMillimeters(style.SpaceAfterMm, name, 100);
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
