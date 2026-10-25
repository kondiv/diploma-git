using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

/// <summary>Native WordprocessingML features missing from the OfficeIMO paragraph facade.</summary>
internal static partial class BaselineWordDocumentFormatting
{
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace Rel = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace Ct = "http://schemas.openxmlformats.org/package/2006/content-types";
    private const string StylePrefix = "DiplomaGit";
    private const string TextRunStyle = "DiplomaGitText";
    private const string HeadingNumberStyle = "DiplomaGitHeadingNumber";

    internal static SemanticBlockStyleDefinition GetBlockStyle(DocumentStyleDefinition style, DocumentBlockType type) =>
        style.BlockStyles.Styles.FirstOrDefault(item => item.Kind.ToString() == type.ToString())
        ?? style.BlockStyles.Get(type switch
        {
            DocumentBlockType.Image => SemanticBlockKind.Figure,
            DocumentBlockType.TableOfContents => SemanticBlockKind.TocEntry1,
            _ when HeadingLevel(type) >= 0 => SemanticBlockKind.Heading4,
            _ => SemanticBlockKind.Body
        });

    private static int HeadingLevel(DocumentBlockType type) =>
        type.ToString() is var name && name.StartsWith("Heading", StringComparison.Ordinal)
        && int.TryParse(name[7..], out var level) ? level - 1 : -1;

    internal static byte[] Write(byte[] bytes, DocumentContent content, DocumentStyleDefinition? requestedStyle)
    {
        var style = requestedStyle ?? DocumentStyleDefinition.Gost7322017();
        using var stream = new MemoryStream();
        stream.Write(bytes);
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            var document = Load(zip, "word/document.xml");
            var body = document.Root!.Element(W + "body")!;
            var paragraphs = body.Elements(W + "p").ToArray();
            var definitions = Load(zip, "word/styles.xml");
            foreach (var id in new[] { TextRunStyle, HeadingNumberStyle })
                if (!definitions.Root!.Elements(W + "style").Any(item => (string?)item.Attribute(W + "styleId") == id))
                    definitions.Root.Add(new XElement(W + "style", new XAttribute(W + "type", "character"),
                        new XAttribute(W + "styleId", id), new XElement(W + "name", new XAttribute(W + "val", id))));
            foreach (var bold in new[] { true, false })
            {
                var id = bold ? "DiplomaGitManualBold" : "DiplomaGitManualNotBold";
                if (!definitions.Root!.Elements(W + "style").Any(item => (string?)item.Attribute(W + "styleId") == id))
                    definitions.Root.Add(new XElement(W + "style", new XAttribute(W + "type", "character"),
                        new XAttribute(W + "styleId", id), new XElement(W + "name", new XAttribute(W + "val", id)),
                        new XElement(W + "rPr", new XElement(W + "b", new XAttribute(W + "val", bold ? "1" : "0")),
                            new XElement(W + "bCs", new XAttribute(W + "val", bold ? "1" : "0")))));
            }
            var relationships = Load(zip, "word/_rels/document.xml.rels");
            var numbering = new XDocument(new XElement(W + "numbering"));
            var listIds = new Dictionary<string, int>();
            var previousList = string.Empty;
            var groupIndex = 0;
            var nextNumberingId = 0;
            var headingCounters = new int[9];
            var blocks = content.Blocks.ToArray();
            if (paragraphs.Length != blocks.Length)
                throw new InvalidOperationException("Число абзацев DOCX не совпадает с числом блоков.");

            for (var index = 0; index < blocks.Length; index++)
            {
                var block = blocks[index];
                var paragraph = paragraphs[index];
                var blockStyle = GetBlockStyle(style, block.Type);
                var properties = paragraph.Element(W + "pPr") ?? new XElement(W + "pPr");
                if (properties.Parent is null) paragraph.AddFirst(properties);
                var headingLevel = HeadingLevel(block.Type);
                var styleId = IsContentsTitle(block) ? "DiplomaGitTocTitle" : headingLevel >= 0 ? block.Type.ToString() : StylePrefix + block.Type;
                Set(properties, "pStyle", styleId);
                if (!definitions.Root!.Elements(W + "style").Any(item => (string?)item.Attribute(W + "styleId") == styleId))
                {
                    definitions.Root.Add(new XElement(W + "style", new XAttribute(W + "type", "paragraph"),
                        new XAttribute(W + "styleId", styleId),
                        new XElement(W + "name", new XAttribute(W + "val", block.Type.ToString())),
                        new XElement(W + "basedOn", new XAttribute(W + "val", headingLevel >= 0 ? "Normal" : HeadingBase(block.Type))),
                        new XElement(W + "qFormat")));
                }

                ApplyParagraph(properties, blockStyle.Paragraph);
                if (headingLevel >= 0 || block.Type == DocumentBlockType.StructuralHeading)
                {
                    properties.Element(W + "numPr")?.Remove();
                    Set(properties, "outlineLvl", IsContentsTitle(block) ? 9 : Math.Max(headingLevel, 0));
                }
                // Runs inherit the already-applied style, so a link cannot reset fonts or spacing.
                var baseRun = paragraph.Descendants(W + "rPr").FirstOrDefault();
                paragraph.Elements().Where(item => item.Name != W + "pPr").Remove();
                if (block.Bookmark is not null)
                    paragraph.Add(new XElement(W + "bookmarkStart", new XAttribute(W + "id", index), new XAttribute(W + "name", block.Bookmark)));
                var runs = block.Runs ?? [new DocumentTextRun { Text = block.Text }];
                if (string.Concat(runs.Select(item => item.Text)) != block.Text)
                    throw new ArgumentException("Текст runs не совпадает с text.");
                foreach (var run in runs)
                {
                    var runProperties = baseRun is null ? new XElement(W + "rPr") : new XElement(baseRun);
                    ApplyRun(runProperties, blockStyle.Paragraph);
                    Set(runProperties, "rStyle", TextRunStyle);
                    if (run.Bold is { } manualBold)
                    {
                        Set(runProperties, "rStyle", manualBold ? "DiplomaGitManualBold" : "DiplomaGitManualNotBold");
                        Toggle(runProperties, "b", manualBold);
                        Toggle(runProperties, "bCs", manualBold);
                    }
                    var element = new XElement(W + "r", runProperties, TextNodes(run.Text));
                    if (run.Link is null) paragraph.Add(element);
                    else
                    {
                        if (!SafeLink(run.Link)) throw new ArgumentException("Недопустимая ссылка.");
                        Set(runProperties, "color", style.InlineStyles.HyperlinkColor.TrimStart('#'));
                        Set(runProperties, "u", style.InlineStyles.HyperlinkUnderline ? "single" : "none");
                        var hyperlink = new XElement(W + "hyperlink", new XAttribute(W + "history", "1"), element);
                        if (run.Link.StartsWith('#')) hyperlink.SetAttributeValue(W + "anchor", run.Link[1..]);
                        else
                        {
                            var relationshipId = "dgLink" + Guid.NewGuid().ToString("N");
                            relationships.Root!.Add(new XElement(Rel + "Relationship",
                                new XAttribute("Id", relationshipId), new XAttribute("Target", run.Link),
                                new XAttribute("TargetMode", "External"),
                                new XAttribute("Type", R.NamespaceName + "/hyperlink")));
                            hyperlink.SetAttributeValue(R + "id", relationshipId);
                        }
                        paragraph.Add(hyperlink);
                    }
                }
                var nativeStyle = definitions.Root!.Elements(W + "style")
                    .Single(item => (string?)item.Attribute(W + "styleId") == styleId);
                if (headingLevel >= 0)
                {
                    nativeStyle.SetAttributeValue(W + "customStyle", null);
                    var name = nativeStyle.Element(W + "name");
                    if (name is null)
                        nativeStyle.AddFirst(new XElement(W + "name", new XAttribute(W + "val", "heading " + (headingLevel + 1))));
                    else
                        name.SetAttributeValue(W + "val", "heading " + (headingLevel + 1));
                }
                if (nativeStyle.Element(W + "pPr") is null || headingLevel >= 0)
                {
                    nativeStyle.Element(W + "pPr")?.Remove();
                    nativeStyle.Element(W + "rPr")?.Remove();
                    var styleProperties = new XElement(properties);
                    styleProperties.Element(W + "pStyle")?.Remove();
                    var styleRun = baseRun is null ? new XElement(W + "rPr") : new XElement(baseRun);
                    ApplyRun(styleRun, blockStyle.Paragraph);
                    nativeStyle.Add(styleProperties, styleRun);
                }
                if (block.Bookmark is not null)
                    paragraph.Add(new XElement(W + "bookmarkEnd", new XAttribute(W + "id", index)));

                if (blockStyle.List is { } list)
                {
                    if (block.ListLevel is < 1 or > 9 || block.ListStartAt is < 1 or > 999999)
                        throw new ArgumentOutOfRangeException(nameof(content), "Уровень списка 1–9, начало нумерации 1–999999.");
                    var key = block.ListId is null
                        ? (previousList == block.Type.ToString() ? previousList + groupIndex : block.Type.ToString() + ++groupIndex)
                        : block.Type + ":" + block.ListId;
                    if (!listIds.TryGetValue(key, out var id) || block.ListStartAt.HasValue)
                    {
                        id = ++nextNumberingId;
                        listIds[key] = id;
                        AddNumbering(numbering.Root!, id, list, block.ListStartAt ?? 1, blockStyle.Paragraph);
                    }
                    properties.Element(W + "numPr")?.Remove();
                    properties.Element(W + "ind")?.Remove();
                    properties.Add(new XElement(W + "ind",
                        new XAttribute(W + "left", Twips(list.LeftIndentMm + ((block.ListLevel ?? list.Level) - 1) * 12.5m)),
                        new XAttribute(W + "right", Twips(blockStyle.Paragraph.RightIndentMm)),
                        new XAttribute(W + "hanging", Twips(list.HangingIndentMm))));
                    properties.Add(new XElement(W + "numPr",
                        new XElement(W + "ilvl", new XAttribute(W + "val", (block.ListLevel ?? list.Level) - 1)),
                        new XElement(W + "numId", new XAttribute(W + "val", id))));
                    previousList = block.Type.ToString();
                }
                else previousList = string.Empty;

                var structuralHeading = block.Type == DocumentBlockType.Heading1 && block.Text.Trim().ToUpperInvariant()
                    is "ВВЕДЕНИЕ" or "ЗАКЛЮЧЕНИЕ" or "СОДЕРЖАНИЕ" or "СПИСОК ИСПОЛЬЗОВАННЫХ ИСТОЧНИКОВ" or "СПИСОК ИСТОЧНИКОВ";
                if (headingLevel >= 0 && !structuralHeading)
                {
                    headingCounters[headingLevel]++;
                    Array.Clear(headingCounters, headingLevel + 1, headingCounters.Length - headingLevel - 1);
                }
                if (style.Rules.HeadingNumbering.Enabled && headingLevel >= 0 && !structuralHeading
                    && headingLevel < style.Rules.HeadingNumbering.MaximumDepth
                    && headingCounters.Take(headingLevel + 1).All(counter => counter > 0))
                {
                    var number = string.Join(style.Rules.HeadingNumbering.Separator, headingCounters.Take(headingLevel + 1))
                        + (style.Rules.HeadingNumbering.TrailingPeriod ? "." : string.Empty)
                        + style.Rules.HeadingNumbering.NumberSuffix;
                    var numberProperties = new XElement(W + "rPr");
                    ApplyRun(numberProperties, blockStyle.Paragraph);
                    Set(numberProperties, "rStyle", HeadingNumberStyle);
                    properties.AddAfterSelf(new XElement(W + "r", numberProperties, TextNodes(number)));
                }
            }

            WriteObjects(zip, body, paragraphs, blocks, style, relationships, definitions);
            ApplyLayout(zip, document, style.Layout);
            NormalizeOrder(document);
            NormalizeOrder(definitions);
            Save(zip, "word/document.xml", document);
            Save(zip, "word/styles.xml", definitions);
            Save(zip, "word/_rels/document.xml.rels", relationships);
            if (nextNumberingId > 0)
            {
                NormalizeOrder(numbering);
                Save(zip, "word/numbering.xml", numbering);
                EnsurePart(zip, relationships, "numbering", "numbering.xml", "application/vnd.openxmlformats-officedocument.wordprocessingml.numbering+xml");
                Save(zip, "word/_rels/document.xml.rels", relationships);
            }
        }
        return stream.ToArray();
    }

    internal static DocumentContent Read(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        var document = Load(zip, "word/document.xml");
        var relationships = zip.GetEntry("word/_rels/document.xml.rels") is null
            ? new XDocument(new XElement(Rel + "Relationships")) : Load(zip, "word/_rels/document.xml.rels");
        var targets = relationships.Root!.Elements(Rel + "Relationship")
            .Where(item => ((string?)item.Attribute("Type"))?.EndsWith("/hyperlink", StringComparison.Ordinal) == true)
            .ToDictionary(item => (string)item.Attribute("Id")!, item => (string)item.Attribute("Target")!);
        var body = document.Root?.Element(W + "body") ?? throw new InvalidDataException("DOCX body отсутствует.");
        var blocks = new List<DocumentBlock>();
        var seenLists = new HashSet<string>();
        var numbering = zip.GetEntry("word/numbering.xml") is null ? null : Load(zip, "word/numbering.xml");
        foreach (var paragraph in body.Elements())
        {
            if (ReadObject(zip, paragraph, relationships) is { } richBlock)
            {
                blocks.Add(richBlock);
                continue;
            }
            if (paragraph.Name != W + "p") continue;
            if ((string?)paragraph.Element(W + "pPr")?.Element(W + "pStyle")?.Attribute(W + "val") == "DiplomaGitTableTail") continue;

            var styleId = (string?)paragraph.Element(W + "pPr")?.Element(W + "pStyle")?.Attribute(W + "val");
            var type = styleId == "DiplomaGitTocTitle" ? DocumentBlockType.StructuralHeading
                : styleId?.StartsWith(StylePrefix, StringComparison.Ordinal) == true
                && Enum.TryParse<DocumentBlockType>(styleId[StylePrefix.Length..], out var semanticType) && Enum.IsDefined(semanticType)
                    ? semanticType : styleId switch
                    {
                        "Heading1" => DocumentBlockType.Heading1,
                        "Heading2" => DocumentBlockType.Heading2,
                        "Heading3" => DocumentBlockType.Heading3,
                        "Heading4" => DocumentBlockType.Heading4,
                        "Heading5" => DocumentBlockType.Heading5, "Heading6" => DocumentBlockType.Heading6,
                        "Heading7" => DocumentBlockType.Heading7, "Heading8" => DocumentBlockType.Heading8,
                        "Heading9" => DocumentBlockType.Heading9,
                        _ => DocumentBlockType.Paragraph
                    };
            var runs = new List<DocumentTextRun>();
            foreach (var child in paragraph.Descendants(W + "r"))
            {
                var text = ReadText(child);
                if (text.Length == 0) continue;
                string? link = null;
                var hyperlink = child.Ancestors(W + "hyperlink").FirstOrDefault();
                if (hyperlink is not null)
                {
                    if (hyperlink.Attribute(W + "anchor") is { } anchor) link = "#" + anchor.Value;
                    else if (hyperlink.Attribute(R + "id") is { } id) targets.TryGetValue(id.Value, out link);
                    if (link is not null && !SafeLink(link)) link = null;
                }
                var runProperties = child.Element(W + "rPr");
                var runStyle = (string?)runProperties?.Element(W + "rStyle")?.Attribute(W + "val");
                if (runStyle == HeadingNumberStyle && HeadingLevel(type) >= 0)
                    continue;
                bool? bold = runStyle switch
                {
                    "DiplomaGitManualBold" => true,
                    "DiplomaGitManualNotBold" => false,
                    _ => null
                };
                // In files made by this codec ordinary rPr holds the profile, not a manual override.
                if (bold is null && runStyle != TextRunStyle && styleId?.StartsWith(StylePrefix, StringComparison.Ordinal) != true
                    && runProperties?.Element(W + "b") is { } boldProperty)
                    bold = (string?)boldProperty.Attribute(W + "val") is not ("0" or "false" or "off");
                runs.Add(new DocumentTextRun { Text = text, Link = link, Bold = bold });
            }
            var numId = (string?)paragraph.Element(W + "pPr")?.Element(W + "numPr")?.Element(W + "numId")?.Attribute(W + "val");
            var level = (int?)paragraph.Element(W + "pPr")?.Element(W + "numPr")?.Element(W + "ilvl")?.Attribute(W + "val");
            if (type is not (DocumentBlockType.NumberedList or DocumentBlockType.UnorderedList
                or DocumentBlockType.LetteredList or DocumentBlockType.BibliographyItem))
            {
                numId = null;
                level = null;
            }
            int? start = null;
            if (numId is not null && seenLists.Add(numId) && numbering is not null)
            {
                var abstractId = (string?)numbering.Root!.Elements(W + "num").Single(item => (string?)item.Attribute(W + "numId") == numId)
                    .Element(W + "abstractNumId")?.Attribute(W + "val");
                start = (int?)numbering.Root.Elements(W + "abstractNum").Single(item => (string?)item.Attribute(W + "abstractNumId") == abstractId)
                    .Elements(W + "lvl").Single(item => (int?)item.Attribute(W + "ilvl") == (level ?? 0)).Element(W + "start")?.Attribute(W + "val");
                if (start == 1) start = null;
            }
            blocks.Add(new DocumentBlock
            {
                Type = type, Text = string.Concat(runs.Select(item => item.Text)),
                Runs = runs.Any(item => item.Link is not null || item.Bold.HasValue) ? runs : null,
                ListId = numId, ListLevel = level + 1,
                ListStartAt = start,
                Bookmark = paragraph.Elements(W + "bookmarkStart").Select(e => (string?)e.Attribute(W + "name"))
                    .FirstOrDefault(name => name is not null && !name.StartsWith("_dg_toc_", StringComparison.Ordinal))
            });
        }
        return new DocumentContent { Blocks = blocks };
    }

    private static string HeadingBase(DocumentBlockType type) => type switch
    {
        DocumentBlockType.StructuralHeading => "Heading1",
        DocumentBlockType.Heading1 or DocumentBlockType.Heading2 or DocumentBlockType.Heading3 or DocumentBlockType.Heading4 => type.ToString(),
        _ => "Normal"
    };

    private static void ApplyParagraph(XElement properties, ParagraphStyleDefinition style)
    {
        Set(properties, "jc", style.Alignment == TextAlignment.Justify ? "both" : Lower(style.Alignment));
        Toggle(properties, "keepNext", style.KeepWithNext);
        Toggle(properties, "keepLines", style.KeepLinesTogether);
        Toggle(properties, "pageBreakBefore", style.PageBreakBefore);
        Toggle(properties, "widowControl", style.WidowControl);
        properties.Element(W + "spacing")?.Remove();
        properties.Add(new XElement(W + "spacing", new XAttribute(W + "before", Twips(style.SpaceBeforeMm)),
            new XAttribute(W + "after", Twips(style.SpaceAfterMm)),
            new XAttribute(W + "line", Number(BaselineGoogleDocsLineSpacing.AutoUnits(style))),
            new XAttribute(W + "lineRule", "auto")));
        properties.Element(W + "ind")?.Remove();
        properties.Add(new XElement(W + "ind", new XAttribute(W + "left", Twips(style.LeftIndentMm)),
            new XAttribute(W + "right", Twips(style.RightIndentMm)),
            new XAttribute(W + (style.FirstLineIndentMm < 0 ? "hanging" : "firstLine"), Twips(Math.Abs(style.FirstLineIndentMm)))));
        Toggle(properties, "suppressAutoHyphens", style.SuppressHyphenation);
        Toggle(properties, "contextualSpacing", style.Advanced.ContextualSpacing);
        Toggle(properties, "bidi", style.Advanced.RightToLeft);
        if (style.FirstLineIndentMm < 0)
        {
            var indent = properties.Element(W + "ind") ?? new XElement(W + "ind");
            indent.Attribute(W + "firstLine")?.Remove();
            indent.SetAttributeValue(W + "hanging", Twips(-style.FirstLineIndentMm));
            if (indent.Parent is null) properties.Add(indent);
        }
        if (style.Advanced.ShadingColor is { } shading)
            properties.Add(new XElement(W + "shd", new XAttribute(W + "val", "clear"), new XAttribute(W + "fill", shading.TrimStart('#'))));
        if (style.Advanced.Tabs.Count > 0)
        {
            properties.Element(W + "tabs")?.Remove();
            properties.Add(new XElement(W + "tabs", style.Advanced.Tabs.Select(tab => new XElement(W + "tab",
                new XAttribute(W + "val", Lower(tab.Alignment)), new XAttribute(W + "pos", Twips(tab.PositionMm)),
                new XAttribute(W + "leader", Leader(tab.Leader))))));
        }
        else
        {
            properties.Element(W + "tabs")?.Remove();
            properties.Add(new XElement(W + "tabs", Enumerable.Range(1, (int)(420 / style.Advanced.DefaultTabStopMm))
                .Select(index => new XElement(W + "tab", new XAttribute(W + "val", "left"),
                    new XAttribute(W + "pos", Twips(style.Advanced.DefaultTabStopMm * index))))));
        }
        var border = style.Advanced.Borders;
        var borders = new XElement(W + "pBdr");
        foreach (var (name, enabled) in new[] { ("top", border.Top), ("bottom", border.Bottom), ("left", border.Left), ("right", border.Right), ("between", border.Between) })
            if (enabled) borders.Add(new XElement(W + name,
                new XAttribute(W + "val", Lower(border.Pattern)), new XAttribute(W + "sz", Number(border.WidthPt * 8)),
                new XAttribute(W + "space", Number(border.DistancePt)), new XAttribute(W + "color", border.Color.TrimStart('#'))));
        if (borders.HasElements) properties.Add(borders);
    }

    private static void ApplyRun(XElement properties, ParagraphStyleDefinition style)
    {
        var advanced = style.Advanced;
        properties.Element(W + "rFonts")?.Remove();
        properties.Add(new XElement(W + "rFonts", new XAttribute(W + "ascii", style.FontFamily),
            new XAttribute(W + "hAnsi", style.FontFamily), new XAttribute(W + "eastAsia", style.FontFamily), new XAttribute(W + "cs", style.FontFamily)));
        Set(properties, "sz", Number(style.FontSizePt * 2));
        Set(properties, "szCs", Number(style.FontSizePt * 2));
        Set(properties, "color", style.Color.TrimStart('#'));
        Set(properties, "spacing", Number(style.CharacterSpacingPt * 20));
        Toggle(properties, "b", style.Bold);
        Toggle(properties, "bCs", style.Bold);
        Toggle(properties, "i", style.Italic);
        Toggle(properties, "strike", style.StrikeThrough);
        Toggle(properties, "caps", style.TextTransform == TextTransform.Uppercase);
        Toggle(properties, "smallCaps", style.SmallCaps);
        Set(properties, "u", style.Underline ? Lower(advanced.UnderlinePattern) : "none");
        Set(properties, "w", style.CharacterScalePercent);
        Set(properties, "position", Number(advanced.PositionPt * 2));
        Set(properties, "kern", Number(advanced.KerningPt * 2));
        Set(properties, "vertAlign", Lower(advanced.ScriptPosition));
        Toggle(properties, "dstrike", advanced.DoubleStrikeThrough);
        Toggle(properties, "vanish", advanced.Hidden);
        Toggle(properties, "outline", advanced.Outline);
        Toggle(properties, "shadow", advanced.Shadow);
        if (advanced.HighlightColor is { } highlight)
            properties.Add(new XElement(W + "shd", new XAttribute(W + "val", "clear"), new XAttribute(W + "fill", highlight.TrimStart('#'))));
        if (style.Underline)
        {
            Set(properties, "u", Lower(advanced.UnderlinePattern));
            properties.Element(W + "u")!.SetAttributeValue(W + "color", advanced.UnderlineColor.TrimStart('#'));
        }
    }

    private static void ApplyLayout(ZipArchive zip, XDocument document, DocumentLayoutDefinition layout)
    {
        foreach (var section in document.Descendants(W + "sectPr"))
        {
            Set(section, "vAlign", layout.Page.VerticalAlignment == PageVerticalAlignment.Justify ? "both" : Lower(layout.Page.VerticalAlignment));
            section.Element(W + "cols")?.SetAttributeValue(W + "equalWidth", layout.Page.Columns.EqualWidth ? "1" : "0");
        }
        var settings = Load(zip, "word/settings.xml");
        Toggle(settings.Root!, "autoHyphenation", layout.AutoHyphenation);
        Toggle(settings.Root!, "updateFields", true);
        NormalizeOrder(settings);
        Save(zip, "word/settings.xml", settings);
        var relationships = Load(zip, "word/_rels/document.xml.rels");
        var variants = document.Descendants().Where(element => element.Name == W + "headerReference" || element.Name == W + "footerReference")
            .Select(element => new { Id = (string?)element.Attribute(R + "id"), Type = (string?)element.Attribute(W + "type") })
            .ToDictionary(item => item.Id!, item => item.Type);
        foreach (var path in zip.Entries.Select(entry => entry.FullName)
            .Where(path => System.Text.RegularExpressions.Regex.IsMatch(path, "^word/(header|footer)[0-9]+\\.xml$")).ToArray())
        {
            var part = Load(zip, path);
            var relationshipId = (string?)relationships.Root!.Elements().FirstOrDefault(item =>
                (string?)item.Attribute("Target") == path[5..] || (string?)item.Attribute("Target") == "/" + path)?.Attribute("Id");
            var variant = relationshipId is null ? null : variants.GetValueOrDefault(relationshipId);
            var isHeader = path.Contains("/header", StringComparison.Ordinal);
            var contentStyle = (isHeader, variant) switch
            {
                (true, "first") => layout.HeaderFooter.FirstPageHeader ?? HeaderFooterContentDefinition.Empty,
                (false, "first") => layout.HeaderFooter.FirstPageFooter ?? HeaderFooterContentDefinition.Empty,
                (true, "even") => layout.HeaderFooter.EvenPageHeader ?? layout.HeaderFooter.Header,
                (false, "even") => layout.HeaderFooter.EvenPageFooter ?? layout.HeaderFooter.Footer,
                _ => isHeader ? layout.HeaderFooter.Header : layout.HeaderFooter.Footer
            };
            var paragraphStyle = contentStyle.Paragraph;
            foreach (var paragraph in part.Descendants(W + "p"))
            {
                SetDelayedPageNumber(paragraph, layout.PageNumbering);
                var properties = paragraph.Element(W + "pPr") ?? new XElement(W + "pPr");
                if (properties.Parent is null) paragraph.AddFirst(properties);
                // Keep separately chosen alignment of the page-number paragraph.
                var alignment = properties.Element(W + "jc") is { } jc ? new XElement(jc) : null;
                ApplyParagraph(properties, paragraphStyle);
                if (alignment is not null) { properties.Element(W + "jc")?.Remove(); properties.Add(alignment); }
                foreach (var run in paragraph.Descendants(W + "r"))
                {
                    var runProperties = run.Element(W + "rPr") ?? new XElement(W + "rPr");
                    if (runProperties.Parent is null) run.AddFirst(runProperties);
                    ApplyRun(runProperties, paragraphStyle);
                }
            }
            NormalizeOrder(part);
            Save(zip, path, part);
        }
    }

    private static void AddNumbering(XElement numbering, int id, ListLayoutDefinition list, int start,
        ParagraphStyleDefinition paragraphStyle, string separator = ".", string suffix = "space",
        IReadOnlyList<ParagraphStyleDefinition>? levelStyles = null)
    {
        var definition = new XElement(W + "abstractNum", new XAttribute(W + "abstractNumId", id),
            new XElement(W + "multiLevelType", new XAttribute(W + "val", "multilevel")));
        for (var index = 0; index < 9; index++)
        {
            var numberTemplate = list.IncludeParentNumbers
                ? string.Join(separator, Enumerable.Range(1, index + 1).Select(level => "%" + level))
                : "%" + (index + 1);
            var marker = list.Marker.Replace("%1", numberTemplate, StringComparison.Ordinal);
            var runProperties = new XElement(W + "rPr");
            ApplyRun(runProperties, levelStyles is null ? paragraphStyle : levelStyles[Math.Min(index, levelStyles.Count - 1)]);
            definition.Add(new XElement(W + "lvl", new XAttribute(W + "ilvl", index),
                new XElement(W + "start", new XAttribute(W + "val", start)),
                new XElement(W + "numFmt", new XAttribute(W + "val", list.NumberFormat switch
                {
                    ListNumberFormat.Arabic => "decimal", ListNumberFormat.LowerRussianLetter => "russianLower",
                    ListNumberFormat.UpperRussianLetter => "russianUpper", _ => Lower(list.NumberFormat)
                })),
                new XElement(W + "lvlRestart", new XAttribute(W + "val", list.RestartAfterHigherLevel ? index : 0)),
                new XElement(W + "suff", new XAttribute(W + "val", suffix)),
                new XElement(W + "lvlText", new XAttribute(W + "val", marker)),
                new XElement(W + "lvlJc", new XAttribute(W + "val", "left")),
                new XElement(W + "pPr", new XElement(W + "ind",
                    new XAttribute(W + "left", Twips(list.LeftIndentMm + index * 12.5m)),
                    new XAttribute(W + "hanging", Twips(list.HangingIndentMm)))), runProperties));
        }
        // All abstract definitions must precede numbering instances in WordprocessingML.
        var firstInstance = numbering.Element(W + "num");
        if (firstInstance is null) numbering.Add(definition); else firstInstance.AddBeforeSelf(definition);
        numbering.Add(new XElement(W + "num", new XAttribute(W + "numId", id),
            new XElement(W + "abstractNumId", new XAttribute(W + "val", id))));
    }

    private static IEnumerable<XElement> TextNodes(string text)
    {
        var pieces = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        for (var index = 0; index < pieces.Length; index++)
        {
            if (index > 0) yield return new XElement(W + "br");
            var tabs = pieces[index].Split('\t');
            for (var tab = 0; tab < tabs.Length; tab++)
            {
                if (tab > 0) yield return new XElement(W + "tab");
                yield return new XElement(W + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), tabs[tab]);
            }
        }
    }

    private static string ReadText(XElement element) => string.Concat(element.DescendantsAndSelf()
        .Where(item => item.Name == W + "t" || item.Name == W + "tab" || item.Name == W + "br")
        .Select(item => item.Name == W + "tab" ? "\t" : item.Name == W + "br" ? "\n" : item.Value));

    private static bool SafeLink(string link) => link.Length <= 2048 &&
        (System.Text.RegularExpressions.Regex.IsMatch(link, "^#[A-Za-z_][A-Za-z0-9_]{0,39}$")
            || Uri.TryCreate(link, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "mailto");

    private static void EnsurePart(ZipArchive zip, XDocument relationships, string type, string target, string contentType)
    {
        if (!relationships.Root!.Elements().Any(item => (string?)item.Attribute("Type") == R.NamespaceName + "/" + type))
            relationships.Root.Add(new XElement(Rel + "Relationship", new XAttribute("Id", "dg" + type),
                new XAttribute("Type", R.NamespaceName + "/" + type), new XAttribute("Target", target)));
        var types = Load(zip, "[Content_Types].xml");
        if (!types.Root!.Elements().Any(item => (string?)item.Attribute("PartName") == "/word/" + target))
            types.Root.Add(new XElement(Ct + "Override", new XAttribute("PartName", "/word/" + target), new XAttribute("ContentType", contentType)));
        Save(zip, "[Content_Types].xml", types);
    }

    private static XDocument Load(ZipArchive zip, string path)
    {
        using var source = (zip.GetEntry(path) ?? throw new InvalidDataException($"Отсутствует {path}.")).Open();
        return XDocument.Load(source);
    }

    private static void Save(ZipArchive zip, string path, XDocument value)
    {
        zip.GetEntry(path)?.Delete();
        using var target = zip.CreateEntry(path).Open();
        value.Save(target);
    }

    private static void Set(XElement parent, string name, object value)
    {
        parent.Element(W + name)?.Remove();
        parent.Add(new XElement(W + name, new XAttribute(W + "val", value)));
    }
    private static void Toggle(XElement parent, string name, bool value) => Set(parent, name, value ? "1" : "0");
    private static string Number(decimal value) => Math.Round(value, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture);
    private static string Twips(decimal mm) => Number(mm * 1440m / 25.4m);
    private static string Lower<T>(T value) where T : Enum => char.ToLowerInvariant(value.ToString()[0]) + value.ToString()[1..];
    private static string Leader(TabLeader leader) => leader switch { TabLeader.Dots => "dot", TabLeader.Dashes => "hyphen", TabLeader.Line => "underscore", _ => "none" };

    private static void NormalizeOrder(XDocument document)
    {
        // Let the installed Open XML SDK order properties against the actual schema.
        foreach (var element in document.Descendants().Where(item => item.Name.Namespace == W
            && item.Name.LocalName is "pPr" or "rPr" or "sectPr" or "settings").Reverse().ToArray())
        {
            DocumentFormat.OpenXml.OpenXmlCompositeElement typed = element.Name.LocalName switch
            {
                "pPr" => new DocumentFormat.OpenXml.Wordprocessing.ParagraphProperties(element.ToString()),
                "rPr" => new DocumentFormat.OpenXml.Wordprocessing.RunProperties(element.ToString()),
                "sectPr" => new DocumentFormat.OpenXml.Wordprocessing.SectionProperties(element.ToString()),
                _ => new DocumentFormat.OpenXml.Wordprocessing.Settings(element.ToString())
            };
            var children = typed.ChildElements.ToArray();
            typed.RemoveAllChildren();
            foreach (var child in children)
                typed.AddChild(child, throwOnError: true);
            element.ReplaceWith(XElement.Parse(typed.OuterXml));
        }
    }
}
