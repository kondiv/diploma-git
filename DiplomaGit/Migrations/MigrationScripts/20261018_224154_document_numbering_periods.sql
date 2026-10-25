-- Upgrade only the previous standard numbering settings; keep custom formats,
-- other style properties and the schema-v1 snapshot unchanged.
UPDATE document_styles
SET formatting = jsonb_set(formatting, '{rules,headingNumbering,trailingPeriod}', 'true'::jsonb),
    updated_at_utc = now()
WHERE formatting->>'schemaVersion' = '2'
  AND formatting #> '{rules,headingNumbering}' =
      '{"enabled":true,"maximumDepth":4,"separator":".","numberSuffix":" ","trailingPeriod":false}'::jsonb;

UPDATE document_styles AS styles
SET formatting = jsonb_set(styles.formatting, '{blockStyles,styles}', (
        SELECT jsonb_agg(
            CASE WHEN block->>'kind' = 'NumberedList'
                      AND block #>> '{list,numberFormat}' = 'Arabic'
                      AND block #>> '{list,marker}' = '%1)'
                 THEN jsonb_set(block, '{list,marker}', '"%1."'::jsonb)
                 ELSE block END ORDER BY position)
        FROM jsonb_array_elements(styles.formatting #> '{blockStyles,styles}')
            WITH ORDINALITY AS blocks(block, position)
    )),
    updated_at_utc = now()
WHERE styles.formatting->>'schemaVersion' = '2'
  AND EXISTS (
      SELECT 1 FROM jsonb_array_elements(styles.formatting #> '{blockStyles,styles}') AS blocks(block)
      WHERE block->>'kind' = 'NumberedList'
        AND block #>> '{list,numberFormat}' = 'Arabic'
        AND block #>> '{list,marker}' = '%1)'
  );
