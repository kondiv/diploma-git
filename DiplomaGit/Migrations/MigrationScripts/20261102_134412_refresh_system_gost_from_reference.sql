BEGIN;

UPDATE document_styles AS style
SET formatting = jsonb_set(
    jsonb_set(
        jsonb_set(
            jsonb_set(
                jsonb_set(
                    jsonb_set(
                        jsonb_set(
                            jsonb_set(style.formatting, '{layout,page,marginRightMm}', '10'::jsonb),
                            '{layout,headerFooter,headerDistanceMm}', '12.7'::jsonb),
                        '{layout,headerFooter,footerDistanceMm}', '12.7'::jsonb),
                    '{layout,headerFooter,differentFirstPage}', 'false'::jsonb),
                '{layout,pageNumbering,startAt}', '3'::jsonb),
            '{layout,pageNumbering,firstNumberedPage}', '1'::jsonb),
        '{layout,pageNumbering,showOnFirstPage}', 'true'::jsonb),
    '{blockStyles,styles}',
    (
        SELECT jsonb_agg(
            CASE block ->> 'kind'
                WHEN 'StructuralHeading' THEN jsonb_set(block, '{paragraph}',
                    block -> 'paragraph' || jsonb_build_object(
                        'fontSizePt', 18, 'alignment', 'Center', 'firstLineIndentMm', 0,
                        'spaceBeforeMm', 0, 'spaceAfterMm', 4.23, 'pageBreakBefore', true,
                        'bold', true, 'textTransform', 'Uppercase'))
                WHEN 'Heading1' THEN jsonb_set(block, '{paragraph}',
                    block -> 'paragraph' || jsonb_build_object(
                        'fontSizePt', 18, 'alignment', 'Justify', 'firstLineIndentMm', 12.5,
                        'spaceBeforeMm', 0, 'spaceAfterMm', 4.23, 'pageBreakBefore', true,
                        'bold', true))
                WHEN 'Heading2' THEN jsonb_set(block, '{paragraph}',
                    block -> 'paragraph' || jsonb_build_object(
                        'fontSizePt', 16, 'alignment', 'Justify', 'firstLineIndentMm', 12.5,
                        'spaceBeforeMm', 8.47, 'spaceAfterMm', 4.23, 'pageBreakBefore', false,
                        'bold', true))
                WHEN 'Heading3' THEN jsonb_set(block, '{paragraph}',
                    block -> 'paragraph' || jsonb_build_object(
                        'fontSizePt', 14, 'alignment', 'Justify', 'firstLineIndentMm', 12.5,
                        'spaceBeforeMm', 8.47, 'spaceAfterMm', 4.23, 'pageBreakBefore', false,
                        'bold', true))
                WHEN 'Heading4' THEN jsonb_set(block, '{paragraph}',
                    block -> 'paragraph' || jsonb_build_object(
                        'fontSizePt', 13, 'alignment', 'Justify', 'firstLineIndentMm', 12.5,
                        'spaceBeforeMm', 8.47, 'spaceAfterMm', 4.23, 'pageBreakBefore', false,
                        'bold', true))
                WHEN 'FigureCaption' THEN jsonb_set(
                    jsonb_set(block, '{paragraph}', block -> 'paragraph' || jsonb_build_object(
                        'fontSizePt', 12, 'bold', true, 'italic', false, 'alignment', 'Center',
                        'firstLineIndentMm', 0, 'spaceBeforeMm', 0, 'spaceAfterMm', 0,
                        'lineSpacing', jsonb_build_object('mode', 'Multiple', 'value', 1.5, 'unit', 'Multiplier'))),
                    '{caption,separator}', '" - "'::jsonb)
                WHEN 'TableCaption' THEN jsonb_set(
                    jsonb_set(block, '{paragraph}', block -> 'paragraph' || jsonb_build_object(
                        'fontSizePt', 12, 'bold', false, 'italic', true, 'alignment', 'Left',
                        'firstLineIndentMm', 0, 'spaceBeforeMm', 0, 'spaceAfterMm', 0,
                        'lineSpacing', jsonb_build_object('mode', 'Multiple', 'value', 1.5, 'unit', 'Multiplier'))),
                    '{caption,separator}', '" - "'::jsonb)
                WHEN 'TableHeader' THEN jsonb_set(block, '{paragraph}',
                    block -> 'paragraph' || jsonb_build_object(
                        'fontSizePt', 10, 'bold', true, 'alignment', 'Left', 'firstLineIndentMm', 0,
                        'lineSpacing', jsonb_build_object('mode', 'Multiple', 'value', 1.5, 'unit', 'Multiplier')))
                WHEN 'TableCell' THEN jsonb_set(block, '{paragraph}',
                    block -> 'paragraph' || jsonb_build_object(
                        'fontSizePt', 10, 'bold', false, 'alignment', 'Left', 'firstLineIndentMm', 0,
                        'lineSpacing', jsonb_build_object('mode', 'Multiple', 'value', 1.5, 'unit', 'Multiplier')))
                WHEN 'Table' THEN jsonb_set(block, '{table}',
                    block -> 'table' || jsonb_build_object(
                        'borderWidthPt', 1, 'borderColor', '#000000', 'cellPaddingMm', 1.76,
                        'widthMode', 'Fixed', 'widthPercent', 100))
                ELSE block
            END
            ORDER BY ordinal
        )
        FROM jsonb_array_elements(style.formatting -> 'blockStyles' -> 'styles')
            WITH ORDINALITY AS blocks(block, ordinal)
    )
),
updated_at_utc = CURRENT_TIMESTAMP
WHERE style.id = '019a68f0-0000-7000-8000-000000000001'
  AND style.formatting ->> 'schemaVersion' = '2';

COMMIT;
