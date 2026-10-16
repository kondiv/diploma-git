BEGIN;

INSERT INTO document_styles
(
    id,
    name,
    created_by_user_id,
    group_id,
    formatting,
    created_at_utc,
    updated_at_utc
)
VALUES
(
    '019a68f0-0000-7000-8000-000000000001',
    'ГОСТ 7.32-2017',
    NULL,
    NULL,
    '{
      "schemaVersion": 1,
      "page": {
        "size": "A4",
        "orientation": "Portrait",
        "marginLeftMm": 30,
        "marginRightMm": 15,
        "marginTopMm": 20,
        "marginBottomMm": 20
      },
      "body": {
        "fontFamily": "Times New Roman",
        "fontSizePt": 14,
        "color": "#000000",
        "bold": false,
        "italic": false,
        "underline": false,
        "alignment": "Justify",
        "lineSpacing": 1.5,
        "firstLineIndentMm": 12.5,
        "leftIndentMm": 0,
        "rightIndentMm": 0,
        "spaceBeforeMm": 0,
        "spaceAfterMm": 0,
        "pageBreakBefore": false,
        "keepWithNext": false
      },
      "heading1": {
        "fontFamily": "Times New Roman",
        "fontSizePt": 14,
        "color": "#000000",
        "bold": true,
        "italic": false,
        "underline": false,
        "alignment": "Left",
        "lineSpacing": 1.5,
        "firstLineIndentMm": 12.5,
        "leftIndentMm": 0,
        "rightIndentMm": 0,
        "spaceBeforeMm": 0,
        "spaceAfterMm": 0,
        "pageBreakBefore": true,
        "keepWithNext": true
      },
      "heading2": {
        "fontFamily": "Times New Roman",
        "fontSizePt": 14,
        "color": "#000000",
        "bold": true,
        "italic": false,
        "underline": false,
        "alignment": "Left",
        "lineSpacing": 1.5,
        "firstLineIndentMm": 12.5,
        "leftIndentMm": 0,
        "rightIndentMm": 0,
        "spaceBeforeMm": 0,
        "spaceAfterMm": 0,
        "pageBreakBefore": false,
        "keepWithNext": true
      }
    }'::jsonb,
    CURRENT_TIMESTAMP,
    CURRENT_TIMESTAMP
)
ON CONFLICT (id) DO NOTHING;

-- Earlier placeholder styles stored only an empty JSON object. Convert them to the
-- typed schema so every style can be safely deserialized by the application.
UPDATE document_styles
SET formatting = (
    SELECT formatting
    FROM document_styles
    WHERE id = '019a68f0-0000-7000-8000-000000000001'
)
WHERE id <> '019a68f0-0000-7000-8000-000000000001'
  AND NOT (
      formatting ? 'page'
      AND formatting ? 'body'
      AND formatting ? 'heading1'
      AND formatting ? 'heading2'
  );

INSERT INTO document_templates
(
    id,
    name,
    created_by_user_id,
    group_id,
    style_id,
    structure,
    created_at_utc,
    updated_at_utc
)
VALUES
(
    '019a68f0-0000-7000-8000-000000000002',
    'Курсовая и дипломная работа',
    NULL,
    NULL,
    '019a68f0-0000-7000-8000-000000000001',
    '{
      "schemaVersion": 1,
      "sections": [
        { "key": "title-page", "title": "Титульный лист", "kind": "TitlePage", "required": true, "repeatable": false, "children": [] },
        { "key": "table-of-contents", "title": "Содержание", "kind": "TableOfContents", "required": true, "repeatable": false, "children": [] },
        { "key": "introduction", "title": "Введение", "kind": "Structural", "required": true, "repeatable": false, "children": [] },
        { "key": "theoretical-part", "title": "Теоретическая часть", "kind": "Chapter", "required": true, "repeatable": false, "children": [] },
        { "key": "practical-part", "title": "Практическая часть", "kind": "Chapter", "required": true, "repeatable": false, "children": [] },
        { "key": "conclusion", "title": "Заключение", "kind": "Structural", "required": true, "repeatable": false, "children": [] },
        { "key": "bibliography", "title": "Список использованных источников", "kind": "Bibliography", "required": true, "repeatable": false, "children": [] },
        { "key": "appendix", "title": "Приложение", "kind": "Appendix", "required": false, "repeatable": true, "children": [] }
      ]
    }'::jsonb,
    CURRENT_TIMESTAMP,
    CURRENT_TIMESTAMP
)
ON CONFLICT (id) DO NOTHING;

UPDATE document_templates
SET structure = (
    SELECT structure
    FROM document_templates
    WHERE id = '019a68f0-0000-7000-8000-000000000002'
)
WHERE id <> '019a68f0-0000-7000-8000-000000000002'
  AND NOT (structure ? 'sections');

COMMIT;
