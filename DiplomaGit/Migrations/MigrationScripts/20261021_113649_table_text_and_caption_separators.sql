-- Preserve all other profile settings; only replace previous standard caption separators.
UPDATE document_styles AS styles
SET formatting = jsonb_set(styles.formatting, '{blockStyles,styles}', (
    SELECT jsonb_agg(CASE
        WHEN block->>'kind' IN ('TableCaption', 'FigureCaption')
         AND btrim(block #>> '{caption,separator}') IN ('—', '–', '−', '-', '•', '')
        THEN jsonb_set(block, '{caption,separator}', '" - "'::jsonb)
        ELSE block END ORDER BY position)
    FROM jsonb_array_elements(styles.formatting #> '{blockStyles,styles}') WITH ORDINALITY AS entries(block, position)
)), updated_at_utc = now()
WHERE styles.formatting->>'schemaVersion' = '2'
AND EXISTS (
    SELECT 1 FROM jsonb_array_elements(styles.formatting #> '{blockStyles,styles}') AS entries(block)
    WHERE block->>'kind' IN ('TableCaption', 'FigureCaption')
      AND btrim(block #>> '{caption,separator}') IN ('—', '–', '−', '-', '•', '')
      AND block #>> '{caption,separator}' <> ' - '
);

-- Correct the inherited body indentation only in the built-in profile.
-- Personal/group profiles retain their explicitly stored indentation.
UPDATE document_styles AS styles
SET formatting = jsonb_set(styles.formatting, '{blockStyles,styles}', (
    SELECT jsonb_agg(CASE
        WHEN block->>'kind' IN ('TableCell', 'TableHeader')
         AND block #> '{paragraph,firstLineIndentMm}' = '12.5'::jsonb
        THEN jsonb_set(block, '{paragraph,firstLineIndentMm}', '0'::jsonb)
        ELSE block END ORDER BY position)
    FROM jsonb_array_elements(styles.formatting #> '{blockStyles,styles}') WITH ORDINALITY AS entries(block, position)
)), updated_at_utc = now()
WHERE styles.created_by_user_id IS NULL AND styles.group_id IS NULL
AND styles.formatting->>'schemaVersion' = '2'
AND EXISTS (
    SELECT 1 FROM jsonb_array_elements(styles.formatting #> '{blockStyles,styles}') AS entries(block)
    WHERE block->>'kind' IN ('TableCell', 'TableHeader')
      AND block #> '{paragraph,firstLineIndentMm}' = '12.5'::jsonb
);
