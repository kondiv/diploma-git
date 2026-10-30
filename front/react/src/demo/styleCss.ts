import type { CSSProperties } from 'react';
import type { ElementFormat } from './types';
import { documentLineHeightPt } from '../documents/lineMetrics';

/**
 * Приблизительная экранная проекция формата элемента. Точное оформление — задача
 * серверного автоформатирования `.docx`; здесь достаточно наглядного предпросмотра.
 */
export function elementCss(format: ElementFormat): CSSProperties {
  return {
    fontFamily: `${format.fontFamily.trim().toLowerCase() === 'calibri' ? "'DiplomaGit Calibri Cyrillic', " : ''}'${format.fontFamily}', 'Times New Roman', serif`,
    fontSize: `${format.fontSize}pt`,
    fontWeight: format.bold ? 700 : 400,
    fontStyle: format.italic ? 'italic' : 'normal',
    textDecoration: [format.underline ? 'underline' : '', format.strikeThrough ? 'line-through' : ''].join(' ') || 'none',
    color: format.color,
    letterSpacing: format.characterSpacingPt ? `${format.characterSpacingPt}pt` : undefined,
    textTransform: format.uppercase ? 'uppercase' : 'none',
    textAlign: format.alignment,
    lineHeight: `${format.lineHeightPt ?? documentLineHeightPt(format.fontFamily, format.fontSize, format.lineSpacing)}pt`,
    marginTop: `${format.spaceBefore}pt`,
    marginBottom: `${format.spaceAfter}pt`,
    marginLeft: `${format.indentLeft}mm`,
    marginRight: `${format.indentRight ?? 0}mm`,
    textIndent: `${format.firstLineIndent}mm`,
    breakBefore: format.pageBreakBefore ? 'column' : 'auto',
    breakAfter: format.keepWithNext ? 'avoid-column' : 'auto',
    breakInside: format.keepLinesTogether ? 'avoid-column' : 'auto',
    widows: format.widowControl === false ? 1 : 2,
    orphans: format.widowControl === false ? 1 : 2,
  };
}
