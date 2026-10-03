import type { CSSProperties } from 'react';
import type { ElementFormat } from './types';

/**
 * Приблизительная экранная проекция формата элемента. Точное оформление — задача
 * серверного автоформатирования `.docx`; здесь достаточно наглядного предпросмотра.
 */
export function elementCss(format: ElementFormat): CSSProperties {
  return {
    fontFamily: `'${format.fontFamily}', 'Times New Roman', serif`,
    fontSize: `${format.fontSize}pt`,
    fontWeight: format.bold ? 700 : 400,
    fontStyle: format.italic ? 'italic' : 'normal',
    textDecoration: format.underline ? 'underline' : 'none',
    textTransform: format.uppercase ? 'uppercase' : 'none',
    textAlign: format.alignment,
    lineHeight: format.lineSpacing * 1.15,
    marginTop: `${format.spaceBefore}pt`,
    marginBottom: `${format.spaceAfter}pt`,
    marginLeft: `${format.indentLeft}mm`,
    textIndent: `${format.firstLineIndent}mm`,
  };
}
