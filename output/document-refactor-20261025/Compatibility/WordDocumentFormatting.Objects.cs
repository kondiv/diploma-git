using System.IO.Compression;
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class BaselineWordDocumentFormatting
{
    private static bool IsContentsTitle(DocumentBlock block) => block.Type == DocumentBlockType.StructuralHeading
        && block.Text.Trim().ToUpperInvariant() is "СОДЕРЖАНИЕ" or "ОГЛАВЛЕНИЕ";
    private static string ReadParagraphText(XElement element) =>
        string.Concat(element.Descendants(W + "r").Select(ReadText));
    private static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private static readonly XNamespace Wp = "http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing";
    private static readonly XNamespace Pic = "http://schemas.openxmlformats.org/drawingml/2006/picture";

    private static XElement StyledParagraph(string text, ParagraphStyleDefinition style)
    {
        var pPr = new XElement(W + "pPr");
        var rPr = new XElement(W + "rPr");
        ApplyParagraph(pPr, style);
        ApplyRun(rPr, style);
        return new XElement(W + "p", pPr, new XElement(W + "r", rPr, TextNodes(text)));
    }

    private static void WriteObjects(ZipArchive zip, XElement body, XElement[] paragraphs,
        DocumentBlock[] blocks, DocumentStyleDefinition style, XDocument relationships, XDocument definitions)
    {
        var footnotes = new XDocument(new XElement(W + "footnotes",
            new XElement(W + "footnote", new XAttribute(W + "type", "separator"), new XAttribute(W + "id", -1),
                new XElement(W + "p", new XElement(W + "r", new XElement(W + "separator")))),
            new XElement(W + "footnote", new XAttribute(W + "type", "continuationSeparator"), new XAttribute(W + "id", 0),
                new XElement(W + "p", new XElement(W + "r", new XElement(W + "continuationSeparator"))))));
        var noteId = 0;
        for (var index = 0; index < blocks.Length; index++)
        {
            var block = blocks[index];
            var paragraph = paragraphs[index];
            if (block.Type == DocumentBlockType.Table && block.Table is { } table)
            {
                var layout = style.BlockStyles.Get(SemanticBlockKind.Table).Table!;
                var columns = table.Rows[0].Count;
                var borders = new XElement(W + "tblBorders");
                foreach (var edge in new[] { "top", "left", "bottom", "right", "insideH", "insideV" })
                    borders.Add(new XElement(W + edge, new XAttribute(W + "val", "single"),
                        new XAttribute(W + "sz", Number(layout.BorderWidthPt * 8)),
                        new XAttribute(W + "color", layout.BorderColor.TrimStart('#'))));
                var margins = new XElement(W + "tblCellMar");
                foreach (var edge in new[] { "top", "left", "bottom", "right" })
                    margins.Add(new XElement(W + edge, new XAttribute(W + "w", Twips(layout.CellPaddingMm)), new XAttribute(W + "type", "dxa")));
                var native = new XElement(W + "tbl", new XElement(W + "tblPr",
                    new XElement(W + "tblW", new XAttribute(W + "w", Number(layout.WidthPercent * 50)), new XAttribute(W + "type", "pct")),
                    borders, new XElement(W + "tblLayout", new XAttribute(W + "type", layout.WidthMode == TableWidthMode.Fixed ? "fixed" : "autofit")), margins,
                    new XElement(W + "tblLook", new XAttribute(W + "firstRow", table.HeaderRow ? "1" : "0"))),
                    new XElement(W + "tblGrid", Enumerable.Range(0, columns).Select(_ => new XElement(W + "gridCol", new XAttribute(W + "w", 9000 / columns)))));
                for (var row = 0; row < table.Rows.Count; row++)
                {
                    var properties = new XElement(W + "trPr");
                    if (!layout.AllowRowBreakAcrossPages) properties.Add(new XElement(W + "cantSplit"));
                    if (row == 0 && table.HeaderRow && layout.RepeatHeaderRow) properties.Add(new XElement(W + "tblHeader"));
                    var cellStyle = style.BlockStyles.Get(row == 0 && table.HeaderRow ? SemanticBlockKind.TableHeader : SemanticBlockKind.TableCell).Paragraph;
                    native.Add(new XElement(W + "tr", properties, table.Rows[row].Select(cell => new XElement(W + "tc",
                        new XElement(W + "tcPr", new XElement(W + "tcW", new XAttribute(W + "w", 9000 / columns), new XAttribute(W + "type", "dxa"))),
                        StyledParagraph(cell, cellStyle)))));
                }
                paragraph.ReplaceWith(native);
                WrapCaption(native, block, blocks, index, style, definitions);
            }
            else if (block.Type == DocumentBlockType.Image && block.Image is { } image)
            {
                var file = "media/dg" + index + (image.ContentType == "image/png" ? ".png" : ".jpg");
                var entry = zip.CreateEntry("word/" + file);
                using (var target = entry.Open()) target.Write(Convert.FromBase64String(image.DataBase64));
                var id = "dgImage" + index;
                relationships.Root!.Add(new XElement(Rel + "Relationship", new XAttribute("Id", id),
                    new XAttribute("Type", R.NamespaceName + "/image"), new XAttribute("Target", file)));
                var types = Load(zip, "[Content_Types].xml");
                types.Root!.Add(new XElement(Ct + "Override", new XAttribute("PartName", "/word/" + file), new XAttribute("ContentType", image.ContentType)));
                Save(zip, "[Content_Types].xml", types);
                var pageWidth = (style.Layout.Page.Size, style.Layout.Page.Orientation) switch
                {
                    (PageSize.A3, PageOrientation.Landscape) => 420m, (PageSize.A3, _) => 297m,
                    (_, PageOrientation.Landscape) => 297m, _ => 210m
                };
                var maxWidth = (pageWidth - style.Layout.Page.MarginLeftMm - style.Layout.Page.MarginRightMm)
                    * (style.BlockStyles.Get(SemanticBlockKind.Figure).ObjectLayout?.MaxWidthPercent ?? 100) / 100;
                var scale = Math.Min(1m, maxWidth / image.WidthMm);
                var cx = Number(image.WidthMm * scale * 36000);
                var cy = Number(image.HeightMm * scale * 36000);
                var drawing = new XElement(W + "drawing", new XElement(Wp + "inline",
                    new XElement(Wp + "extent", new XAttribute("cx", cx), new XAttribute("cy", cy)),
                    new XElement(Wp + "docPr", new XAttribute("id", index + 1), new XAttribute("name", "Image"), new XAttribute("descr", image.AltText)),
                    new XElement(A + "graphic", new XElement(A + "graphicData", new XAttribute("uri", Pic.NamespaceName),
                        new XElement(Pic + "pic", new XElement(Pic + "nvPicPr",
                            new XElement(Pic + "cNvPr", new XAttribute("id", 0), new XAttribute("name", "Image")), new XElement(Pic + "cNvPicPr")),
                            new XElement(Pic + "blipFill", new XElement(A + "blip", new XAttribute(R + "embed", id)),
                                new XElement(A + "stretch", new XElement(A + "fillRect"))),
                            new XElement(Pic + "spPr", new XElement(A + "xfrm", new XElement(A + "off", new XAttribute("x", 0), new XAttribute("y", 0)),
                                new XElement(A + "ext", new XAttribute("cx", cx), new XAttribute("cy", cy))),
                                new XElement(A + "prstGeom", new XAttribute("prst", "rect"), new XElement(A + "avLst"))))))));
                paragraph.Elements().Where(e => e.Name != W + "pPr").Remove();
                Set(paragraph.Element(W + "pPr")!, "jc", Lower(style.BlockStyles.Get(SemanticBlockKind.Figure).ObjectLayout?.Alignment ?? TextAlignment.Center));
                paragraph.Add(new XElement(W + "r", drawing));
                WrapCaption(paragraph, block, blocks, index, style, definitions);
            }
            else if (block.Type == DocumentBlockType.Footnote)
            {
                noteId++;
                var note = StyledParagraph(block.Text, style.BlockStyles.Get(SemanticBlockKind.Footnote).Paragraph);
                var markerStyle = new XElement(note.Element(W + "r")!.Element(W + "rPr")!);
                Set(markerStyle, "vertAlign", "superscript");
                note.Element(W + "pPr")!.AddAfterSelf(new XElement(W + "r", markerStyle, new XElement(W + "footnoteRef")));
                footnotes.Root!.Add(new XElement(W + "footnote", new XAttribute(W + "id", noteId), note));
                paragraph.Elements().Where(e => e.Name != W + "pPr").Remove();
                paragraph.Add(new XElement(W + "r", new XElement(W + "rPr", new XElement(W + "vertAlign", new XAttribute(W + "val", "superscript"))),
                    new XElement(W + "footnoteReference", new XAttribute(W + "id", noteId))));
            }
            else if (block.Type == DocumentBlockType.PageBreak)
            {
                paragraph.Elements().Where(e => e.Name != W + "pPr").Remove();
                paragraph.Add(new XElement(W + "r", new XElement(W + "br", new XAttribute(W + "type", "page"))));
            }
            else if (block.Type == DocumentBlockType.TableOfContents)
            {
                var entries = new List<XElement>();
                var rule = style.Rules.TableOfContents;
                for (var level = 1; level <= 9; level++)
                {
                    var tocStyle = style.BlockStyles.Get((SemanticBlockKind)((int)SemanticBlockKind.TocEntry1 + Math.Min(level - 1, 3))).Paragraph;
                    var pPr = new XElement(W + "pPr");
                    var rPr = new XElement(W + "rPr");
                    ApplyParagraph(pPr, tocStyle);
                    ApplyRun(rPr, tocStyle);
                    definitions.Root!.Elements(W + "style").Where(e => (string?)e.Attribute(W + "styleId") == "TOC" + level).Remove();
                    definitions.Root.Add(new XElement(W + "style", new XAttribute(W + "type", "paragraph"), new XAttribute(W + "styleId", "TOC" + level),
                        new XElement(W + "name", new XAttribute(W + "val", "toc " + level)), new XElement(W + "basedOn", new XAttribute(W + "val", "Normal")), pPr, rPr));
                }
                for (var heading = 0; heading < blocks.Length; heading++)
                {
                    if (IsContentsTitle(blocks[heading])) continue;
                    var level = HeadingLevel(blocks[heading].Type) + 1;
                    if (blocks[heading].Type == DocumentBlockType.StructuralHeading && rule.IncludeStructuralHeadings) level = 1;
                    if (level < rule.MinimumHeadingLevel || level > rule.MaximumHeadingLevel) continue;
                    var bookmark = "_dg_toc_" + heading;
                    paragraphs[heading].Add(new XElement(W + "bookmarkStart", new XAttribute(W + "id", 100000 + heading), new XAttribute(W + "name", bookmark)),
                        new XElement(W + "bookmarkEnd", new XAttribute(W + "id", 100000 + heading)));
                    var p = StyledParagraph(ReadParagraphText(paragraphs[heading]), style.BlockStyles.Get((SemanticBlockKind)((int)SemanticBlockKind.TocEntry1 + Math.Min(level - 1, 3))).Paragraph);
                    Set(p.Element(W + "pPr")!, "pStyle", "TOC" + level);
                    var runs = p.Elements(W + "r").ToArray();
                    runs.Remove();
                    p.Add(new XElement(W + "hyperlink", new XAttribute(W + "anchor", bookmark), runs));
                    if (rule.IncludePageNumbers)
                    {
                        p.Element(W + "pPr")!.Element(W + "tabs")?.Remove();
                        p.Element(W + "pPr")!.Add(new XElement(W + "tabs", new XElement(W + "tab", new XAttribute(W + "val", "right"),
                            new XAttribute(W + "pos", 8500), new XAttribute(W + "leader", rule.UseDotLeader ? "dot" : "none"))));
                        p.Add(new XElement(W + "r", new XElement(W + "tab")),
                            new XElement(W + "fldSimple", new XAttribute(W + "instr", $" PAGEREF {bookmark} \\h "), new XElement(W + "r", new XElement(W + "t", ""))));
                    }
                    entries.Add(p);
                }
                // Field delimiters belong to the entry paragraphs. Separate marker-only
                // paragraphs acquire Normal's height/spacing when imported by Google Docs.
                if (entries.Count == 0)
                    entries.Add(StyledParagraph("", style.BlockStyles.Get(SemanticBlockKind.TocEntry1).Paragraph));
                var field = new[] { new XElement(W + "r", new XElement(W + "fldChar", new XAttribute(W + "fldCharType", "begin"))),
                    new XElement(W + "r", new XElement(W + "instrText", $" TOC \\o \"{rule.MinimumHeadingLevel}-{rule.MaximumHeadingLevel}\" \\h \\z "
                        + (rule.IncludeStructuralHeadings ? " \\t \"DiplomaGitStructuralHeading,1\" " : "")
                        + (rule.IncludePageNumbers ? "" : " \\n \"1-9\" "))),
                    new XElement(W + "r", new XElement(W + "fldChar", new XAttribute(W + "fldCharType", "separate"))) };
                entries[0].Element(W + "pPr")!.AddAfterSelf(field);
                entries[^1].Add(new XElement(W + "r", new XElement(W + "fldChar", new XAttribute(W + "fldCharType", "end"))));
                foreach (var entry in entries)
                {
                    var entryFormat = entry.Descendants(W + "rPr").First();
                    // Tabs, field delimiters and cached page references must not inherit
                    // the document's body font (which can be larger than TOC text).
                    foreach (var run in entry.Descendants(W + "r").Where(run => run.Element(W + "rPr") is null))
                        run.AddFirst(new XElement(entryFormat));
                }
                paragraph.ReplaceWith(new XElement(W + "sdt", new XElement(W + "sdtPr", new XElement(W + "tag", new XAttribute(W + "val", "DiplomaGitToc"))),
                    new XElement(W + "sdtContent", entries)));
            }
        }
        if (noteId > 0)
        {
            var layout = style.BlockStyles.Get(SemanticBlockKind.Footnote).Footnote!;
            var settings = Load(zip, "word/settings.xml");
            settings.Root!.Element(W + "footnotePr")?.Remove();
            settings.Root.Add(new XElement(W + "footnotePr",
                new XElement(W + "numFmt", new XAttribute(W + "val", layout.MarkerFormat == FootnoteMarkerFormat.Asterisk ? "chicago" : "decimal")),
                new XElement(W + "numRestart", new XAttribute(W + "val", layout.RestartEachPage ? "eachPage" : "continuous"))));
            NormalizeOrder(settings);
            Save(zip, "word/settings.xml", settings);
            NormalizeOrder(footnotes);
            Save(zip, "word/footnotes.xml", footnotes);
            EnsurePart(zip, relationships, "footnotes", "footnotes.xml", "application/vnd.openxmlformats-officedocument.wordprocessingml.footnotes+xml");
        }
        // Word requires a final paragraph after a table; it is tagged so it is not projected as user text.
        if (body.Elements().LastOrDefault(e => e.Name != W + "sectPr")?.Name == W + "tbl")
            body.Element(W + "sectPr")!.AddBeforeSelf(new XElement(W + "p", new XElement(W + "pPr", new XElement(W + "pStyle", new XAttribute(W + "val", "DiplomaGitTableTail")))));
    }

    private static DocumentBlock? ReadObject(ZipArchive zip, XElement element, XDocument relationships)
    {
        var tag = (string?)element.Element(W + "sdtPr")?.Element(W + "tag")?.Attribute(W + "val");
        if (tag is "DiplomaGitTableObject" or "DiplomaGitImageObject")
        {
            var children = element.Element(W + "sdtContent")!.Elements().ToArray();
            var content = children.First(child => (string?)child.Element(W + "pPr")?.Element(W + "pStyle")?.Attribute(W + "val")
                is not ("DiplomaGitTableCaption" or "DiplomaGitFigureCaption"));
            var result = ReadObject(zip, content, relationships)!;
            var caption = children.First(child => child != content);
            var runs = caption.Descendants(W + "r").ToArray();
            var manualPrefix = string.Concat(runs.Where(run =>
                (string?)run.Element(W + "rPr")?.Element(W + "rStyle")?.Attribute(W + "val") == "DiplomaGitManualCaptionPrefix").Select(ReadText));
            return result with
            {
                Caption = string.Concat(runs.Where(run =>
                    (string?)run.Element(W + "rPr")?.Element(W + "rStyle")?.Attribute(W + "val")
                        is not ("DiplomaGitCaptionNumber" or "DiplomaGitManualCaptionPrefix")).Select(ReadText)),
                CaptionPrefix = manualPrefix.Length > 0 ? manualPrefix : null
            };
        }
        if (element.Name == W + "tbl")
            return new DocumentBlock { Type = DocumentBlockType.Table, Text = string.Empty, Table = new DocumentTable
            {
                Rows = element.Elements(W + "tr").Select(row => (IReadOnlyList<string>)row.Elements(W + "tc")
                    .Select(cell => string.Join("\n", cell.Elements(W + "p").Select(ReadParagraphText))).ToArray()).ToArray(),
                HeaderRow = (string?)element.Element(W + "tblPr")?.Element(W + "tblLook")?.Attribute(W + "firstRow") == "1"
                    || element.Element(W + "tr")?.Element(W + "trPr")?.Element(W + "tblHeader") is not null
            } };
        if ((string?)element.Element(W + "sdtPr")?.Element(W + "tag")?.Attribute(W + "val") == "DiplomaGitToc")
            return new DocumentBlock { Type = DocumentBlockType.TableOfContents, Text = string.Empty };
        if (element.Descendants(W + "footnoteReference").FirstOrDefault() is { } reference)
        {
            var note = Load(zip, "word/footnotes.xml").Root!.Elements(W + "footnote")
                .Single(item => (string?)item.Attribute(W + "id") == (string?)reference.Attribute(W + "id"));
            return new DocumentBlock { Type = DocumentBlockType.Footnote, Text = ReadParagraphText(note) };
        }
        if (element.Descendants(W + "br").Any(e => (string?)e.Attribute(W + "type") == "page"))
            return new DocumentBlock { Type = DocumentBlockType.PageBreak, Text = string.Empty };
        if (element.Descendants(A + "blip").FirstOrDefault() is { } blip)
        {
            var target = (string)relationships.Root!.Elements().Single(e => (string?)e.Attribute("Id") == (string?)blip.Attribute(R + "embed")).Attribute("Target")!;
            var path = target.StartsWith('/') ? target[1..] : "word/" + target;
            using var source = zip.GetEntry(path)!.Open();
            using var bytes = new MemoryStream();
            source.CopyTo(bytes);
            var extent = element.Descendants(Wp + "extent").First();
            return new DocumentBlock { Type = DocumentBlockType.Image, Text = string.Empty, Image = new DocumentImage
            {
                DataBase64 = Convert.ToBase64String(bytes.ToArray()), ContentType = path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg",
                AltText = (string?)element.Descendants(Wp + "docPr").FirstOrDefault()?.Attribute("descr") ?? string.Empty,
                WidthMm = decimal.Round((decimal)extent.Attribute("cx")! / 36000, 4), HeightMm = decimal.Round((decimal)extent.Attribute("cy")! / 36000, 4)
            } };
        }
        return null;
    }

    private static IEnumerable<XElement> Field(string instruction)
    {
        yield return new XElement(W + "r", new XElement(W + "fldChar", new XAttribute(W + "fldCharType", "begin")));
        yield return new XElement(W + "r", new XElement(W + "instrText", new XAttribute(XNamespace.Xml + "space", "preserve"), instruction));
        yield return new XElement(W + "r", new XElement(W + "fldChar", new XAttribute(W + "fldCharType", "end")));
    }

    private static void SetDelayedPageNumber(XElement paragraph, PageNumberingDefinition settings)
    {
        if (!settings.Enabled || settings.FirstNumberedPage == 1) return;
        var hasPage = paragraph.Descendants(W + "instrText").Any(e => e.Value.Trim().StartsWith("PAGE", StringComparison.Ordinal))
            || paragraph.Descendants(W + "fldSimple").Any(e => ((string?)e.Attribute(W + "instr"))?.Trim().StartsWith("PAGE", StringComparison.Ordinal) == true);
        if (!hasPage) return;
        paragraph.Elements().Where(e => e.Name != W + "pPr").Remove();
        paragraph.Add(new XElement(W + "r", new XElement(W + "fldChar", new XAttribute(W + "fldCharType", "begin"))),
            new XElement(W + "r", new XElement(W + "instrText", " IF ")), Field(" PAGE \\* Arabic "),
            new XElement(W + "r", new XElement(W + "instrText", $" >= {settings.FirstNumberedPage} \"{settings.Prefix.Replace("\"", "", StringComparison.Ordinal)}")),
            new XElement(W + "r", new XElement(W + "fldChar", new XAttribute(W + "fldCharType", "begin"))),
            new XElement(W + "r", new XElement(W + "instrText", " = ")), Field(" PAGE \\* Arabic "),
            new XElement(W + "r", new XElement(W + "instrText", $" - {settings.FirstNumberedPage} + {settings.StartAt} \\* {settings.Format switch { PageNumberFormat.UpperRoman => "ROMAN", PageNumberFormat.LowerRoman => "roman", PageNumberFormat.UpperLetter => "ALPHABETIC", PageNumberFormat.LowerLetter => "alphabetic", _ => "Arabic" }} ")),
            new XElement(W + "r", new XElement(W + "fldChar", new XAttribute(W + "fldCharType", "end"))),
            new XElement(W + "r", new XElement(W + "instrText", $"{settings.Suffix.Replace("\"", "", StringComparison.Ordinal)}\" \"\" ")),
            new XElement(W + "r", new XElement(W + "fldChar", new XAttribute(W + "fldCharType", "separate"))),
            new XElement(W + "r", new XElement(W + "fldChar", new XAttribute(W + "fldCharType", "end"))));
    }
}
