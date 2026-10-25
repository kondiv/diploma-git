BEGIN;

DO $$
DECLARE
    style_row record;
    old_configuration jsonb;
    page_definition jsonb;
    body_definition jsonb;
    heading1_definition jsonb;
    heading2_definition jsonb;
    compact_definition jsonb;
    structural_heading_definition jsonb;
    caption_definition jsonb;
    toc_definition jsonb;
    header_footer_paragraph jsonb;
    upgraded_configuration jsonb;
BEGIN
    IF EXISTS (
        SELECT 1
        FROM document_styles
        WHERE COALESCE((formatting ->> 'schemaVersion')::integer, 1) NOT IN (1, 2)
    ) THEN
        RAISE EXCEPTION 'Unsupported document style schemaVersion exists; expected 1 or 2';
    END IF;

    FOR style_row IN
        SELECT id, formatting
        FROM document_styles
        WHERE COALESCE((formatting ->> 'schemaVersion')::integer, 1) = 1
        FOR UPDATE
    LOOP
        old_configuration := style_row.formatting;

        page_definition := jsonb_build_object(
            'size', COALESCE(old_configuration #>> '{page,size}', 'A4'),
            'orientation', COALESCE(old_configuration #>> '{page,orientation}', 'Portrait'),
            'marginLeftMm', COALESCE((old_configuration #>> '{page,marginLeftMm}')::numeric, 30),
            'marginRightMm', COALESCE((old_configuration #>> '{page,marginRightMm}')::numeric, 15),
            'marginTopMm', COALESCE((old_configuration #>> '{page,marginTopMm}')::numeric, 20),
            'marginBottomMm', COALESCE((old_configuration #>> '{page,marginBottomMm}')::numeric, 20),
            'gutterMm', 0,
            'mirrorMargins', false,
            'verticalAlignment', 'Top',
            'columns', jsonb_build_object(
                'count', 1,
                'spacingMm', 12.5,
                'equalWidth', true,
                'separator', false
            )
        );

        body_definition := jsonb_build_object(
            'fontFamily', COALESCE(old_configuration #>> '{body,fontFamily}', 'Times New Roman'),
            'fontSizePt', COALESCE((old_configuration #>> '{body,fontSizePt}')::numeric, 14),
            'color', COALESCE(old_configuration #>> '{body,color}', '#000000'),
            'bold', COALESCE((old_configuration #>> '{body,bold}')::boolean, false),
            'italic', COALESCE((old_configuration #>> '{body,italic}')::boolean, false),
            'underline', COALESCE((old_configuration #>> '{body,underline}')::boolean, false),
            'strikeThrough', false,
            'smallCaps', false,
            'textTransform', 'None',
            'characterSpacingPt', 0,
            'characterScalePercent', 100,
            'alignment', COALESCE(old_configuration #>> '{body,alignment}', 'Justify'),
            'firstLineIndentMm', COALESCE((old_configuration #>> '{body,firstLineIndentMm}')::numeric, 12.5),
            'leftIndentMm', COALESCE((old_configuration #>> '{body,leftIndentMm}')::numeric, 0),
            'rightIndentMm', COALESCE((old_configuration #>> '{body,rightIndentMm}')::numeric, 0),
            'spaceBeforeMm', COALESCE((old_configuration #>> '{body,spaceBeforeMm}')::numeric, 0),
            'spaceAfterMm', COALESCE((old_configuration #>> '{body,spaceAfterMm}')::numeric, 0),
            'pageBreakBefore', COALESCE((old_configuration #>> '{body,pageBreakBefore}')::boolean, false),
            'keepWithNext', COALESCE((old_configuration #>> '{body,keepWithNext}')::boolean, false),
            'keepLinesTogether', false,
            'widowControl', true,
            'suppressHyphenation', false
        );
        body_definition := body_definition || jsonb_build_object(
            'lineSpacing', jsonb_build_object(
                'mode', 'Multiple',
                'value', COALESCE((old_configuration #>> '{body,lineSpacing}')::numeric, 1.5),
                'unit', 'Multiplier'
            )
        );

        heading1_definition := body_definition || jsonb_build_object(
            'fontFamily', COALESCE(old_configuration #>> '{heading1,fontFamily}', body_definition ->> 'fontFamily'),
            'fontSizePt', COALESCE((old_configuration #>> '{heading1,fontSizePt}')::numeric, (body_definition ->> 'fontSizePt')::numeric),
            'color', COALESCE(old_configuration #>> '{heading1,color}', body_definition ->> 'color'),
            'bold', COALESCE((old_configuration #>> '{heading1,bold}')::boolean, true),
            'italic', COALESCE((old_configuration #>> '{heading1,italic}')::boolean, false),
            'underline', COALESCE((old_configuration #>> '{heading1,underline}')::boolean, false),
            'alignment', COALESCE(old_configuration #>> '{heading1,alignment}', 'Left'),
            'firstLineIndentMm', COALESCE((old_configuration #>> '{heading1,firstLineIndentMm}')::numeric, 12.5),
            'leftIndentMm', COALESCE((old_configuration #>> '{heading1,leftIndentMm}')::numeric, 0),
            'rightIndentMm', COALESCE((old_configuration #>> '{heading1,rightIndentMm}')::numeric, 0),
            'spaceBeforeMm', COALESCE((old_configuration #>> '{heading1,spaceBeforeMm}')::numeric, 0),
            'spaceAfterMm', COALESCE((old_configuration #>> '{heading1,spaceAfterMm}')::numeric, 0),
            'pageBreakBefore', COALESCE((old_configuration #>> '{heading1,pageBreakBefore}')::boolean, true),
            'keepWithNext', COALESCE((old_configuration #>> '{heading1,keepWithNext}')::boolean, true),
            'keepLinesTogether', true,
            'suppressHyphenation', true
        );
        heading1_definition := heading1_definition || jsonb_build_object(
            'lineSpacing', jsonb_build_object(
                'mode', 'Multiple',
                'value', COALESCE((old_configuration #>> '{heading1,lineSpacing}')::numeric,
                    (old_configuration #>> '{body,lineSpacing}')::numeric, 1.5),
                'unit', 'Multiplier'
            )
        );

        heading2_definition := body_definition || jsonb_build_object(
            'fontFamily', COALESCE(old_configuration #>> '{heading2,fontFamily}', body_definition ->> 'fontFamily'),
            'fontSizePt', COALESCE((old_configuration #>> '{heading2,fontSizePt}')::numeric, (body_definition ->> 'fontSizePt')::numeric),
            'color', COALESCE(old_configuration #>> '{heading2,color}', body_definition ->> 'color'),
            'bold', COALESCE((old_configuration #>> '{heading2,bold}')::boolean, true),
            'italic', COALESCE((old_configuration #>> '{heading2,italic}')::boolean, false),
            'underline', COALESCE((old_configuration #>> '{heading2,underline}')::boolean, false),
            'alignment', COALESCE(old_configuration #>> '{heading2,alignment}', 'Left'),
            'firstLineIndentMm', COALESCE((old_configuration #>> '{heading2,firstLineIndentMm}')::numeric, 12.5),
            'leftIndentMm', COALESCE((old_configuration #>> '{heading2,leftIndentMm}')::numeric, 0),
            'rightIndentMm', COALESCE((old_configuration #>> '{heading2,rightIndentMm}')::numeric, 0),
            'spaceBeforeMm', COALESCE((old_configuration #>> '{heading2,spaceBeforeMm}')::numeric, 0),
            'spaceAfterMm', COALESCE((old_configuration #>> '{heading2,spaceAfterMm}')::numeric, 0),
            'pageBreakBefore', COALESCE((old_configuration #>> '{heading2,pageBreakBefore}')::boolean, false),
            'keepWithNext', COALESCE((old_configuration #>> '{heading2,keepWithNext}')::boolean, true),
            'keepLinesTogether', true,
            'suppressHyphenation', true
        );
        heading2_definition := heading2_definition || jsonb_build_object(
            'lineSpacing', jsonb_build_object(
                'mode', 'Multiple',
                'value', COALESCE((old_configuration #>> '{heading2,lineSpacing}')::numeric,
                    (old_configuration #>> '{body,lineSpacing}')::numeric, 1.5),
                'unit', 'Multiplier'
            )
        );

        compact_definition := body_definition || jsonb_build_object(
            'fontSizePt', 12,
            'lineSpacing', jsonb_build_object('mode', 'Multiple', 'value', 1, 'unit', 'Multiplier')
        );
        structural_heading_definition := heading2_definition || jsonb_build_object(
            'alignment', 'Center',
            'firstLineIndentMm', 0,
            'pageBreakBefore', true,
            'textTransform', 'Uppercase'
        );
        caption_definition := body_definition || jsonb_build_object(
            'alignment', 'Center',
            'lineSpacing', jsonb_build_object('mode', 'Multiple', 'value', 1, 'unit', 'Multiplier'),
            'firstLineIndentMm', 0,
            'keepWithNext', true,
            'suppressHyphenation', true
        );
        toc_definition := body_definition || jsonb_build_object(
            'alignment', 'Left',
            'firstLineIndentMm', 0
        );
        header_footer_paragraph := body_definition || jsonb_build_object(
            'fontSizePt', 10,
            'alignment', 'Center',
            'lineSpacing', jsonb_build_object('mode', 'Multiple', 'value', 1, 'unit', 'Multiplier'),
            'firstLineIndentMm', 0
        );

        upgraded_configuration := jsonb_build_object(
            'schemaVersion', 2,
            'layout', jsonb_build_object(
                'page', page_definition,
                'headerFooter', jsonb_build_object(
                    'headerDistanceMm', 12.5,
                    'footerDistanceMm', 10,
                    'differentFirstPage', true,
                    'differentOddAndEvenPages', false,
                    'header', jsonb_build_object(
                        'enabled', false,
                        'text', '',
                        'alignment', 'Center',
                        'paragraph', header_footer_paragraph
                    ),
                    'footer', jsonb_build_object(
                        'enabled', false,
                        'text', '',
                        'alignment', 'Center',
                        'paragraph', header_footer_paragraph
                    )
                ),
                'pageNumbering', jsonb_build_object(
                    'enabled', true,
                    'startAt', 1,
                    'format', 'Arabic',
                    'position', 'BottomCenter',
                    'showOnFirstPage', false,
                    'prefix', '',
                    'suffix', ''
                ),
                'printMode', 'OneSided',
                'defaultLanguageTag', 'ru-RU',
                'autoHyphenation', false
            ),
            'blockStyles', jsonb_build_object('styles', jsonb_build_array(
                jsonb_build_object('kind', 'Body', 'paragraph', body_definition),
                jsonb_build_object('kind', 'StructuralHeading', 'paragraph', structural_heading_definition),
                jsonb_build_object('kind', 'Heading1', 'paragraph', heading1_definition),
                jsonb_build_object('kind', 'Heading2', 'paragraph', heading2_definition),
                jsonb_build_object('kind', 'Heading3', 'paragraph', heading2_definition),
                jsonb_build_object('kind', 'Heading4', 'paragraph', heading2_definition),
                jsonb_build_object('kind', 'UnorderedList', 'paragraph', body_definition,
                    'list', jsonb_build_object('marker', '-', 'numberFormat', 'Bullet', 'level', 1,
                        'leftIndentMm', 12.5, 'hangingIndentMm', 6.25, 'restartAfterHigherLevel', true)),
                jsonb_build_object('kind', 'LetteredList', 'paragraph', body_definition,
                    'list', jsonb_build_object('marker', '%1)', 'numberFormat', 'LowerRussianLetter', 'level', 1,
                        'leftIndentMm', 12.5, 'hangingIndentMm', 6.25, 'restartAfterHigherLevel', true)),
                jsonb_build_object('kind', 'NumberedList', 'paragraph', body_definition,
                    'list', jsonb_build_object('marker', '%1)', 'numberFormat', 'Arabic', 'level', 1,
                        'leftIndentMm', 12.5, 'hangingIndentMm', 6.25, 'restartAfterHigherLevel', true)),
                jsonb_build_object('kind', 'TocEntry1', 'paragraph', toc_definition,
                    'toc', jsonb_build_object('rightTabStopMm', 165, 'leader', 'Dots', 'includePageNumber', true)),
                jsonb_build_object('kind', 'TocEntry2', 'paragraph', toc_definition || jsonb_build_object('leftIndentMm', 5),
                    'toc', jsonb_build_object('rightTabStopMm', 165, 'leader', 'Dots', 'includePageNumber', true)),
                jsonb_build_object('kind', 'TocEntry3', 'paragraph', toc_definition || jsonb_build_object('leftIndentMm', 10),
                    'toc', jsonb_build_object('rightTabStopMm', 165, 'leader', 'Dots', 'includePageNumber', true)),
                jsonb_build_object('kind', 'TocEntry4', 'paragraph', toc_definition || jsonb_build_object('leftIndentMm', 15),
                    'toc', jsonb_build_object('rightTabStopMm', 165, 'leader', 'Dots', 'includePageNumber', true)),
                jsonb_build_object('kind', 'Figure', 'paragraph', body_definition,
                    'objectLayout', jsonb_build_object('alignment', 'Center', 'maxWidthPercent', 100,
                        'keepWithCaption', true, 'allowA3Section', true)),
                jsonb_build_object('kind', 'FigureCaption', 'paragraph', caption_definition,
                    'caption', jsonb_build_object('position', 'Below', 'label', 'Рисунок', 'separator', ' — ',
                        'endPunctuation', '', 'numbering', jsonb_build_object('scope', 'WithinSection', 'separator', '.', 'startAt', 1))),
                jsonb_build_object('kind', 'Table', 'paragraph', body_definition,
                    'table', jsonb_build_object('borderWidthPt', 0.5, 'borderColor', '#000000',
                        'cellPaddingMm', 1.9, 'repeatHeaderRow', true, 'allowRowBreakAcrossPages', true,
                        'widthMode', 'AutoFitWindow', 'widthPercent', 100)),
                jsonb_build_object('kind', 'TableCaption', 'paragraph', caption_definition || jsonb_build_object('alignment', 'Left'),
                    'caption', jsonb_build_object('position', 'Above', 'label', 'Таблица', 'separator', ' — ',
                        'endPunctuation', '', 'numbering', jsonb_build_object('scope', 'WithinSection', 'separator', '.', 'startAt', 1))),
                jsonb_build_object('kind', 'TableHeader', 'paragraph', compact_definition || jsonb_build_object('alignment', 'Center', 'keepWithNext', true)),
                jsonb_build_object('kind', 'TableCell', 'paragraph', compact_definition),
                jsonb_build_object('kind', 'Formula', 'paragraph', body_definition || jsonb_build_object('alignment', 'Center', 'firstLineIndentMm', 0),
                    'formula', jsonb_build_object('formulaAlignment', 'Center', 'numberAlignment', 'Right',
                        'numberTemplate', '({number})', 'numbering', jsonb_build_object('scope', 'WithinSection', 'separator', '.', 'startAt', 1),
                        'blankLinesBefore', 1, 'blankLinesAfter', 1)),
                jsonb_build_object('kind', 'FormulaExplanation', 'paragraph', body_definition),
                jsonb_build_object('kind', 'Note', 'paragraph', body_definition),
                jsonb_build_object('kind', 'Footnote', 'paragraph', compact_definition || jsonb_build_object('fontSizePt', 10),
                    'footnote', jsonb_build_object('markerFormat', 'ArabicSuperscript', 'separatorWidthMm', 30,
                        'separatorThicknessPt', 0.5, 'restartEachPage', false)),
                jsonb_build_object('kind', 'BibliographyItem', 'paragraph', body_definition,
                    'list', jsonb_build_object('marker', '%1.', 'numberFormat', 'Arabic', 'level', 1,
                        'leftIndentMm', 12.5, 'hangingIndentMm', 6.25, 'restartAfterHigherLevel', true)),
                jsonb_build_object('kind', 'AppendixLabel', 'paragraph', structural_heading_definition),
                jsonb_build_object('kind', 'AppendixTitle', 'paragraph', structural_heading_definition ||
                    jsonb_build_object('textTransform', 'None', 'pageBreakBefore', false)),
                jsonb_build_object('kind', 'TitlePage', 'paragraph', body_definition)
            )),
            'rules', jsonb_build_object(
                'headingNumbering', jsonb_build_object('enabled', true, 'maximumDepth', 4, 'separator', '.',
                    'numberSuffix', ' ', 'trailingPeriod', false),
                'objectNumbering', jsonb_build_object(
                    'figures', jsonb_build_object('scope', 'WithinSection', 'separator', '.', 'startAt', 1),
                    'tables', jsonb_build_object('scope', 'WithinSection', 'separator', '.', 'startAt', 1),
                    'formulas', jsonb_build_object('scope', 'WithinSection', 'separator', '.', 'startAt', 1),
                    'restartInAppendix', true),
                'crossReferences', jsonb_build_object('requireFigureReferences', true, 'requireTableReferences', true,
                    'requireFormulaReferences', false, 'requireAppendixReferences', true),
                'tableOfContents', jsonb_build_object('autoGenerate', true, 'minimumHeadingLevel', 1,
                    'maximumHeadingLevel', 4, 'includeStructuralHeadings', true, 'includePageNumbers', true,
                    'useDotLeader', true),
                'bibliography', jsonb_build_object('descriptionStandard', 'ГОСТ Р 7.0.100-2018',
                    'citationStandard', 'ГОСТ Р 7.0.5-2008', 'ordering', 'FirstCitation',
                    'citationTemplate', '[{number}]'),
                'appendices', jsonb_build_object('startOnNewPage', true, 'requireTextReference', true,
                    'designationSequence', 'АБВГДЕЖИКЛМНПРСТУФХЦШЩЭЮЯ', 'restartObjectNumbering', true),
                'formattingControl', jsonb_build_object('manualFormatting', 'Warn', 'validateStructure', true,
                    'validateNumbering', true, 'validateCrossReferences', true,
                    'validateForbiddenHyphenationInHeadings', true)
            ),
            'sectionOverrides', jsonb_build_array(
                jsonb_build_object('sectionKind', 'TitlePage',
                    'pageNumbering', jsonb_build_object('showNumber', false), 'blockStyles', jsonb_build_array()),
                jsonb_build_object('sectionKind', 'TableOfContents', 'firstBlockStartsOnNewPage', true,
                    'blockStyles', jsonb_build_array()),
                jsonb_build_object('sectionKind', 'Structural', 'firstBlockStartsOnNewPage', true,
                    'defaultHeadingBlock', 'StructuralHeading', 'blockStyles', jsonb_build_array()),
                jsonb_build_object('sectionKind', 'Chapter', 'firstBlockStartsOnNewPage', true,
                    'defaultHeadingBlock', 'Heading1', 'blockStyles', jsonb_build_array()),
                jsonb_build_object('sectionKind', 'Bibliography', 'firstBlockStartsOnNewPage', true,
                    'defaultHeadingBlock', 'StructuralHeading', 'blockStyles', jsonb_build_array()),
                jsonb_build_object('sectionKind', 'Appendix', 'firstBlockStartsOnNewPage', true,
                    'defaultHeadingBlock', 'AppendixLabel', 'restartObjectNumbering', true,
                    'blockStyles', jsonb_build_array())
            ),
            'legacyConfiguration', old_configuration
        );

        UPDATE document_styles
        SET formatting = upgraded_configuration,
            updated_at_utc = CURRENT_TIMESTAMP
        WHERE id = style_row.id;
    END LOOP;
END $$;

COMMIT;
