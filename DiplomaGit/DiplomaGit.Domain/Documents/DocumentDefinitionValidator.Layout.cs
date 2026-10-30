// Проверяет допустимость параметров страниц и колонтитулов в профиле стиля.
using System.Globalization;
using System.Text.RegularExpressions;

namespace DiplomaGit.Domain.Documents;

public static partial class DocumentDefinitionValidator
{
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

        if (page.WidthMm.HasValue != page.HeightMm.HasValue
            || page.WidthMm is <= 0 or > 558.8m || page.HeightMm is <= 0 or > 558.8m)
            throw new ArgumentException("Размер страницы задаётся парой widthMm/heightMm в диапазоне (0; 558.8] мм.");
        width = page.WidthMm ?? width;
        height = page.HeightMm ?? height;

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
        if (headerFooter.FirstPageHeader is not null)
            ValidateHeaderFooterContent(headerFooter.FirstPageHeader, nameof(headerFooter.FirstPageHeader));
        if (headerFooter.FirstPageFooter is not null)
            ValidateHeaderFooterContent(headerFooter.FirstPageFooter, nameof(headerFooter.FirstPageFooter));
        if (headerFooter.EvenPageHeader is not null)
            ValidateHeaderFooterContent(headerFooter.EvenPageHeader, nameof(headerFooter.EvenPageHeader));
        if (headerFooter.EvenPageFooter is not null)
            ValidateHeaderFooterContent(headerFooter.EvenPageFooter, nameof(headerFooter.EvenPageFooter));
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
}
