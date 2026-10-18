-- Replace the former default bullet only. Preserve custom markers and other settings.
UPDATE document_styles AS styles
SET formatting = jsonb_set(styles.formatting, '{blockStyles,styles}', (
        SELECT jsonb_agg(
            CASE WHEN block->>'kind' = 'UnorderedList'
                      AND block #>> '{list,numberFormat}' = 'Bullet'
                      AND block #>> '{list,marker}' = '-'
                 THEN jsonb_set(block, '{list,marker}', '"."'::jsonb)
                 ELSE block END ORDER BY position)
        FROM jsonb_array_elements(styles.formatting #> '{blockStyles,styles}')
            WITH ORDINALITY AS blocks(block, position)
    )),
    updated_at_utc = now()
WHERE styles.formatting->>'schemaVersion' = '2'
  AND EXISTS (
      SELECT 1 FROM jsonb_array_elements(styles.formatting #> '{blockStyles,styles}') AS blocks(block)
      WHERE block->>'kind' = 'UnorderedList'
        AND block #>> '{list,numberFormat}' = 'Bullet'
        AND block #>> '{list,marker}' = '-'
  );
