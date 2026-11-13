// Строит блоки редактора и базовый профиль оформления из импортированного DOCX.
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Documents;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class ImportedDocx
{
    private static readonly XNamespace W = ImportedDocxPackage.Word;
    private static readonly XNamespace Dg = ImportedDocxPackage.Import;
    private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace Relationships = "http://schemas.openxmlformats.org/package/2006/relationships";

    internal static ImportedDocument Prepare(byte[] content)
    {
        using var package = new ImportedDocxPackage(content);
        if (CanReadNativeDocument(package))
        {
            package.ClearImportMetadata();
            var definition = NativeDocumentProfile.Read(package) ?? Read(package).ImportedStyle!;
            DocumentDefinitionValidator.Validate(definition);
            var bytes = package.Save();
            _ = WordDocumentFormatting.Read(bytes);
            return new ImportedDocument(bytes) { Definition = definition, IsNative = true };
        }
        package.MarkImported();
        // Проверяем представление редактора до создания файла в хранилище и записей в БД.
        var projection = Read(package);
        DocumentDefinitionValidator.Validate(projection.ImportedStyle!);
        return new ImportedDocument(package.Save()) { Definition = projection.ImportedStyle! };
    }

    internal static bool IsImported(byte[] content)
    {
        using var package = new ImportedDocxPackage(content);
        return package.IsImported;
    }

    internal static DocumentContent Read(byte[] content)
    {
        using var package = new ImportedDocxPackage(content);
        return Read(package);
    }

    private static DocumentContent Read(ImportedDocxPackage package)
    {
        var resolver = new ImportedDocxStyles(package.ReadRelated("styles"), package.ReadRelated("theme"));
        var relationships = package.DocumentRelationships();
        var numbering = package.ReadRelated("numbering");
        var numbers = new ImportedDocxNumbering(numbering);
        var warnings = new HashSet<string>();
        var blocks = new List<DocumentBlock>();
        foreach (var element in package.Body.Elements().Where(element => element.Name != W + "sectPr"))
        {
            var id = (string?)element.Attribute(Dg + "id");
            var block = ReadBodyElement(
                package, element, resolver, relationships, numbering, numbers, warnings);

            blocks.Add(block with
            {
                BlockId = Guid.TryParse((string?)element.Attribute(XName.Get("id", "urn:diplomagit:block:v1")), out var blockId) ? blockId : null,
                Alignment = WordDocumentFormatting.ReadManualAlignment(element),
                Checked = (bool?)element.Attribute(XName.Get("checked", "urn:diplomagit:block:v1")),
                SourceId = id,
                SourceBookmarks = element.Descendants(W + "bookmarkStart").Select(bookmark => (string?)bookmark.Attribute(W + "name"))
                    .Where(name => name is not null).Cast<string>().Distinct().ToArray()
            });
        }
        KeepImagesWithCaptions(blocks);
        KeepListingCaptionsWithCode(blocks);
        KeepTableCaptionsWithTables(blocks);
        if (package.Document.Descendants(W + "sectPr").Count() > 1)
            warnings.Add("В документе несколько секций. Их параметры сохранены в файле; предпросмотр использует параметры последней секции.");
        if (package.Body.Descendants(W + "headerReference").Any() || package.Body.Descendants(W + "footerReference").Any())
            warnings.Add("Колонтитулы сохранены в файле, но не отображаются в предпросмотре импорта.");
        return new DocumentContent { Blocks = blocks, ImportWarnings = warnings.ToArray(), ImportedStyle = ReadStyle(package, blocks) };
    }

    private static DocumentBlock ReadBodyElement(
        ImportedDocxPackage package,
        XElement element,
        ImportedDocxStyles resolver,
        XDocument? relationships,
        XDocument? numbering,
        ImportedDocxNumbering numbers,
        HashSet<string> warnings)
    {
        var captioned = ReadCaptionedImportedObject(package, element, resolver, relationships, numbering);
        if (captioned is not null)
        {
            return captioned;
        }

        if (IsContentsObject(element))
        {
            return ReadContents(element, resolver, relationships, numbering);
        }

        if (element.Name == W + "p")
        {
            if (IsStandalonePageBreak(element))
            {
                return new DocumentBlock
                {
                    Type = DocumentBlockType.PageBreak,
                    Text = "",
                    IsReadOnly = true
                };
            }

            if (HasTrailingPageBreak(element))
            {
                return ReadParagraphBeforePageBreak(element, resolver, relationships, numbering);
            }

            if (IsEditableParagraph(element))
            {
                var paragraph = ReadParagraph(element, resolver, relationships, numbering);
                return paragraph with
                {
                    DisplayNumber = numbers.Next(resolver.Numbering(element))
                };
            }
        }

        if (element.Name == W + "tbl" && IsSimpleTable(element))
        {
            return ReadTable(element, resolver);
        }

        warnings.Add("Сложные объекты, поля, колонтитулы и секции сохраняются в DOCX. Редактор показывает их упрощённо; изменение сложных объектов недоступно.");
        return ReadUnsupportedBlock(package, element, resolver, relationships, numbering);
    }

    private static DocumentBlock ReadUnsupportedBlock(
        ImportedDocxPackage package,
        XElement element,
        ImportedDocxStyles resolver,
        XDocument? relationships,
        XDocument? numbering)
    {
        var text = string.Concat(element.Descendants(W + "t").Select(text => text.Value));
        var block = element.Name == W + "p" && text.Length > 0
            ? ReadParagraph(element, resolver, relationships, numbering) with
            {
                IsReadOnly = true
            }
            : new DocumentBlock
            {
                Type = DocumentBlockType.Paragraph,
                Text = text.Length > 0 ? text : "[Объект исходного DOCX]",
                IsReadOnly = true
            };

        if (element.Descendants().Any(item => item.Name.LocalName == "blip"))
        {
            block = ReadImage(package, element, resolver, relationships, numbering) ?? block;
        }

        return block;
    }

    private static bool IsStandalonePageBreak(XElement paragraph) =>
        ReadText(paragraph) == "\n"
        && paragraph.Descendants(W + "br").Count(item => (string?)item.Attribute(W + "type") == "page") == 1
        && IsEditableParagraph(paragraph, allowPageBreak: true);

    private static bool IsEditableParagraph(XElement element, bool allowPageBreak = false)
    {
        if (element.Element(W + "pPr")?.Element(W + "sectPr") is not null)
            return false;
        var supported = new HashSet<XName> { W + "p", W + "pPr", W + "r", W + "rPr", W + "t", W + "tab", W + "br",
            W + "cr", W + "hyperlink", W + "bookmarkStart", W + "bookmarkEnd", W + "proofErr", W + "lastRenderedPageBreak" };
        return element.Descendants().Where(child => !child.Ancestors().Any(parent => parent.Name == W + "pPr" || parent.Name == W + "rPr"))
            .All(child => supported.Contains(child.Name))
            && (allowPageBreak || !element.Descendants(W + "br").Any(item => (string?)item.Attribute(W + "type") == "page"));
    }

    private static bool IsSimpleTable(XElement table) =>
        !table.Descendants(W + "tbl").Any()
        && table.Descendants(W + "tc").All(cell => cell.Elements().All(child => child.Name == W + "tcPr" || child.Name == W + "p")
            && cell.Elements(W + "p").All(paragraph => IsEditableParagraph(paragraph)));

    private static DocumentBlock ReadTable(XElement table, ImportedDocxStyles resolver)
    {
        var rows = table.Elements(W + "tr")
            .Select(row => row.Elements(W + "tc").ToArray())
            .ToArray();
        var unsupportedDimensions = rows.Length > 100 || rows.Length == 0
            || rows.Any(row => row.Length != rows[0].Length || row.Length > 20);
        var hasMergedCells = table.Descendants(W + "gridSpan").Any()
            || table.Descendants(W + "vMerge").Any();

        var values = new List<IReadOnlyList<string>>();
        var cellFormatting = new List<IReadOnlyList<ParagraphStyleDefinition>>();
        foreach (var row in rows)
        {
            values.Add(row.Select(ReadCellText).ToArray());
            cellFormatting.Add(row.Select(cell => ReadCellFormatting(cell, resolver)).ToArray());
        }

        return new DocumentBlock
        {
            Type = DocumentBlockType.Table,
            Text = "",
            IsReadOnly = unsupportedDimensions || hasMergedCells,
            Table = new DocumentTable
            {
                Rows = values.ToArray(),
                HeaderRow = table.Element(W + "tr")?.Element(W + "trPr")?.Element(W + "tblHeader") is not null,
                CellFormatting = cellFormatting.ToArray()
            }
        };
    }

    private static string ReadCellText(XElement cell)
    {
        var paragraphs = cell.Elements(W + "p").Select(ReadText);
        return string.Join("\n", paragraphs);
    }

    private static ParagraphStyleDefinition ReadCellFormatting(XElement cell, ImportedDocxStyles resolver)
    {
        var paragraph = cell.Element(W + "p") ?? new XElement(W + "p");
        var firstRun = cell.Descendants(W + "r").FirstOrDefault();

        return resolver.Paragraph(paragraph, firstRun);
    }

    private static DocumentBlock ReadParagraph(XElement paragraph, ImportedDocxStyles resolver, XDocument? relationships, XDocument? numbering)
    {
        var runs = paragraph.Descendants(W + "r").Select((run, index) =>
        {
            var target = ReadHyperlinkTarget(run, relationships);
            var formatting = resolver.Paragraph(paragraph, run);
            return new DocumentTextRun
            {
                Text = (string?)run.Element(W + "rPr")?.Element(W + "rStyle")?.Attribute(W + "val") == "DiplomaGitCheckbox"
                    ? "" : ReadText(run),
                Formatting = formatting,
                Bold = formatting.Bold,
                SourceRunId = index,
                Link = SafeLink(target) ? target : null
            };
        }).Where(run => run.Text.Length > 0).ToArray();
        var heading = resolver.HeadingLevel(paragraph);
        var type = heading is { } level ? Enum.Parse<DocumentBlockType>("Heading" + level) : DocumentBlockType.Paragraph;
        var title = string.Concat(runs.Select(run => run.Text)).Trim().ToUpperInvariant();
        if (title is "АННОТАЦИЯ" or "ОГЛАВЛЕНИЕ" or "СОДЕРЖАНИЕ" or "ВВЕДЕНИЕ"
            or "ЗАКЛЮЧЕНИЕ" or "СПИСОК ИСПОЛЬЗОВАННЫХ ИСТОЧНИКОВ" or "ПРИЛОЖЕНИЯ")
            type = DocumentBlockType.StructuralHeading;
        else if (System.Text.RegularExpressions.Regex.IsMatch(title, @"^ПРИЛОЖЕНИЕ\s+[А-ЯA-Z]$"))
            type = DocumentBlockType.AppendixLabel;
        var num = resolver.Numbering(paragraph);
        var numId = (string?)num?.Element(W + "numId")?.Attribute(W + "val");
        var listLevel = (int?)num?.Element(W + "ilvl")?.Attribute(W + "val") ?? 0;
        var numberFormat = ReadListNumberFormat(numbering, numId, listLevel);
        if (heading is null && numId is not null && numId != "0")
            type = numberFormat == "bullet" ? DocumentBlockType.UnorderedList : DocumentBlockType.NumberedList;
        return new DocumentBlock
        {
            Type = type,
            Text = string.Concat(runs.Select(run => run.Text)),
            Runs = runs,
            Formatting = resolver.Paragraph(paragraph, paragraph.Descendants(W + "r").FirstOrDefault()),
            ListId = heading is null ? numId : null,
            ListLevel = heading is null && numId is not null ? listLevel + 1 : null,
            Bookmark = paragraph.Elements(W + "bookmarkStart").Select(bookmark => (string?)bookmark.Attribute(W + "name"))
                .FirstOrDefault(name => name is not null && System.Text.RegularExpressions.Regex.IsMatch(name, "^[A-Za-z_][A-Za-z0-9_]{0,39}$"))
        };
    }

    private static string? ReadHyperlinkTarget(XElement run, XDocument? relationships)
    {
        var link = run.Ancestors(W + "hyperlink").FirstOrDefault();
        if (link?.Attribute(W + "anchor") is { } anchor)
        {
            return "#" + anchor.Value;
        }

        var relationshipId = (string?)link?.Attribute(R + "id");
        var relationship = relationships?.Root?.Elements(Relationships + "Relationship")
            .FirstOrDefault(item => (string?)item.Attribute("Id") == relationshipId);

        return (string?)relationship?.Attribute("Target");
    }

    private static string? ReadListNumberFormat(XDocument? numbering, string? numberId, int level)
    {
        var instance = numbering?.Root?.Elements(W + "num")
            .FirstOrDefault(item => (string?)item.Attribute(W + "numId") == numberId);
        var abstractId = (string?)instance?.Element(W + "abstractNumId")?.Attribute(W + "val");
        var definition = numbering?.Root?.Elements(W + "abstractNum")
            .FirstOrDefault(item => (string?)item.Attribute(W + "abstractNumId") == abstractId);
        var listDefinition = definition?.Elements(W + "lvl")
            .FirstOrDefault(item => (int?)item.Attribute(W + "ilvl") == level);

        return (string?)listDefinition?.Element(W + "numFmt")?.Attribute(W + "val");
    }

    private static string ReadText(XElement element)
    {
        var textParts = element.DescendantsAndSelf().Select(ReadTextPart);
        return string.Concat(textParts);
    }

    private static string ReadTextPart(XElement element)
    {
        if (element.Name == W + "t")
        {
            return element.Value;
        }

        if (element.Name == W + "tab")
        {
            return "\t";
        }

        if (element.Name == W + "br" || element.Name == W + "cr")
        {
            return "\n";
        }

        return "";
    }

    private static bool SafeLink(string? link) => link is not null && (link.StartsWith('#')
        || Uri.TryCreate(link, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "mailto");

    private static DocumentStyleDefinition ReadStyle(ImportedDocxPackage package, IReadOnlyCollection<DocumentBlock> blocks)
    {
        var baseline = DocumentStyleDefinition.Gost7322017();
        var section = package.Body.Elements(W + "sectPr").LastOrDefault() ?? package.Body.Descendants(W + "sectPr").LastOrDefault();
        var margins = section?.Element(W + "pgMar");
        var pageSize = section?.Element(W + "pgSz");
        var width = ImportedDocxStyles.TwipsToMm(ImportedDocxStyles.Number(pageSize, "w", 12240));
        var height = ImportedDocxStyles.TwipsToMm(ImportedDocxStyles.Number(pageSize, "h", 15840));
        var resolver = new ImportedDocxStyles(package.ReadRelated("styles"), package.ReadRelated("theme"));
        var body = MostCommonParagraph(blocks.Where(block => block.Type == DocumentBlockType.Paragraph))
            ?? resolver.Paragraph(new XElement(W + "p"));
        var styles = InferSemanticStyles(package, resolver, blocks, baseline, body);
        return baseline with
        {
            Layout = baseline.Layout with
            {
                Page = baseline.Layout.Page with
                {
                    WidthMm = width,
                    HeightMm = height,
                    Orientation = width > height ? PageOrientation.Landscape : PageOrientation.Portrait,
                    MarginLeftMm = ImportedDocxStyles.TwipsToMm(ImportedDocxStyles.Number(margins, "left", 1440)),
                    MarginRightMm = ImportedDocxStyles.TwipsToMm(ImportedDocxStyles.Number(margins, "right", 1440)),
                    MarginTopMm = ImportedDocxStyles.TwipsToMm(ImportedDocxStyles.Number(margins, "top", 1440)),
                    MarginBottomMm = ImportedDocxStyles.TwipsToMm(ImportedDocxStyles.Number(margins, "bottom", 1440)),
                    GutterMm = ImportedDocxStyles.TwipsToMm(ImportedDocxStyles.Number(margins, "gutter"))
                },
                PageNumbering = baseline.Layout.PageNumbering with
                {
                    Enabled = false
                }
            },
            BlockStyles = baseline.BlockStyles with
            {
                Styles = styles
            },
            Rules = baseline.Rules with
            {
                HeadingNumbering = baseline.Rules.HeadingNumbering with
                {
                    Enabled = package.Body.Descendants(W + "rStyle").Any(style => (string?)style.Attribute(W + "val") == "DiplomaGitHeadingNumber")
                }
            },
            SectionOverrides = []
        };
    }
}
