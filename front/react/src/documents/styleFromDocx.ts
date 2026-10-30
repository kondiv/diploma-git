import type { DocumentStyleDefinition, ParagraphStyleDefinition } from '../api/documents';
import type { DetectedParagraph, DocxImportResult } from './docxImport';

const clamp = (value: number, min: number, max: number) =>
  Math.min(max, Math.max(min, Math.round(value * 10) / 10));

/** Найденное оформление поверх абзаца базового стиля; значения приводятся к допустимым сервером диапазонам. */
function applyParagraph(
  paragraph: ParagraphStyleDefinition,
  detected: DetectedParagraph | undefined,
  withEmphasis: boolean,
) {
  if (!detected) return paragraph;
  const result = { ...paragraph };
  if (detected.fontFamily?.trim()) result.fontFamily = detected.fontFamily.trim().slice(0, 100);
  if (detected.fontSizePt) result.fontSizePt = clamp(detected.fontSizePt, 6, 72);
  if (detected.alignment) result.alignment = detected.alignment;
  if (detected.lineSpacing) {
    result.lineSpacing =
      detected.lineSpacing.mode === 'Multiple'
        ? { mode: 'Multiple', value: clamp(detected.lineSpacing.value, 1, 3), unit: 'Multiplier' }
        : {
            mode: detected.lineSpacing.mode,
            value: clamp(detected.lineSpacing.value, 6, 144),
            unit: 'Point',
          };
  }
  if (detected.firstLineIndentMm !== undefined)
    result.firstLineIndentMm = clamp(detected.firstLineIndentMm, -50, 100);
  if (detected.leftIndentMm !== undefined) result.leftIndentMm = clamp(detected.leftIndentMm, -50, 100);
  if (detected.rightIndentMm !== undefined) result.rightIndentMm = clamp(detected.rightIndentMm, -50, 100);
  if (detected.spaceBeforeMm !== undefined) result.spaceBeforeMm = clamp(detected.spaceBeforeMm, 0, 100);
  if (detected.spaceAfterMm !== undefined) result.spaceAfterMm = clamp(detected.spaceAfterMm, 0, 100);
  if (withEmphasis) {
    if (detected.bold !== undefined) result.bold = detected.bold;
    if (detected.italic !== undefined) result.italic = detected.italic;
    if (detected.uppercase !== undefined) result.textTransform = detected.uppercase ? 'Uppercase' : 'None';
  }
  return result;
}

/**
 * Стиль на основе документа: копия базового стиля (обычно системного ГОСТ), в которой поля страницы,
 * основной текст и заголовки заменены найденными в файле. Шрифт основного текста применяется ко всем
 * элементам, чтобы подписи, списки и таблицы не выбивались из документа.
 */
export function styleDefinitionFromDocx(
  base: DocumentStyleDefinition,
  formatting: DocxImportResult['formatting'],
): DocumentStyleDefinition {
  const definition = structuredClone(base);
  const { page, body, headings } = formatting;
  if (page) {
    const width = (page.size === 'A3' ? 297 : 210) * (page.orientation === 'Landscape' ? 297 / 210 : 1);
    const height = (page.size === 'A3' ? 420 : 297) * (page.orientation === 'Landscape' ? 210 / 297 : 1);
    // Поля, не оставляющие места под текст, сервер отклонит — тогда сохраняем поля базового стиля.
    if (
      page.marginLeftMm + page.marginRightMm < width - 20 &&
      page.marginTopMm + page.marginBottomMm < height - 20
    ) {
      Object.assign(definition.layout.page, page);
    }
  }
  const bodyFont = body.fontFamily?.trim();
  const listKinds = new Set(['UnorderedList', 'NumberedList', 'LetteredList', 'BibliographyItem', 'Note']);
  definition.blockStyles.styles = definition.blockStyles.styles.map((block) => {
    let paragraph = block.paragraph;
    if (bodyFont) paragraph = { ...paragraph, fontFamily: bodyFont.slice(0, 100) };
    if (block.kind === 'Body') paragraph = applyParagraph(paragraph, body, false);
    else if (listKinds.has(block.kind) && body.fontSizePt) {
      paragraph = {
        ...paragraph,
        fontSizePt: clamp(body.fontSizePt, 6, 72),
        lineSpacing: applyParagraph(paragraph, body, false).lineSpacing,
      };
    } else if (block.kind in headings) {
      paragraph = applyParagraph(paragraph, headings[block.kind as keyof typeof headings], true);
    }
    return { ...block, paragraph };
  });
  return definition;
}
