/** OpenType hhea (ascender - descender + lineGap) / unitsPerEm.
 * OOXML multiple spacing scales the font line box, not just its point size.
 * Times New Roman 14 pt × 1.5 was verified against Google Docs PDF: 24.148 pt.
 */
const FONT_LINE_BOX: Record<string, number> = {
  'times new roman': 2355 / 2048,
  arial: 2355 / 2048,
  calibri: 2500 / 2048,
  georgia: 2327 / 2048,
  cambria: 2401 / 2048,
};

export function documentLineHeightPt(fontFamily: string, fontSizePt: number, multiple: number): number {
  return fontSizePt * multiple * (FONT_LINE_BOX[fontFamily.trim().toLowerCase()] ?? 1.15);
}

/** Same auto-interval materialization as Infrastructure/GoogleDocsLineSpacing.
 * Google Docs converts native exact/atLeast intervals inconsistently. Keep the
 * profile's mode/value, but write a compatible auto interval in the DOCX.
 */
export function googleDocsLineHeightPt(fontFamily: string, fontSizePt: number,
  spacing: { mode: 'Multiple' | 'Exact' | 'AtLeast'; value: number }): number {
  const size = Math.round(fontSizePt * 2) / 2;
  const natural = documentLineHeightPt(fontFamily, size, 1);
  const points = spacing.mode === 'AtLeast' ? Math.max(spacing.value, natural) : spacing.value;
  const units = spacing.mode === 'Multiple' ? Math.round(spacing.value * 240) : Math.max(1, Math.round(points / natural * 240));
  return natural * units / 240;
}
