import type { BlockType, DemoStyle, ElementFormat, StyleElementKey } from './types';

/** Элементы разметки в порядке показа в редакторе стиля и на панели инструментов. */
export const STYLE_ELEMENTS: { key: StyleElementKey; label: string; description: string }[] = [
  { key: 'heading-1', label: 'Заголовок 1 уровня', description: 'Раздел основной части' },
  { key: 'heading-2', label: 'Заголовок 2 уровня', description: 'Подраздел' },
  { key: 'heading-3', label: 'Заголовок 3 уровня', description: 'Пункт с заголовком' },
  { key: 'body', label: 'Обычный текст', description: 'Основной текст работы' },
  { key: 'numbered-list', label: 'Список с нумерацией', description: 'Арабские цифры со скобкой' },
  { key: 'unordered-list', label: 'Список без нумерации', description: 'Маркер «•»' },
  { key: 'bibliography-item', label: 'Список источников', description: 'Запись библиографии' },
  { key: 'figure-caption', label: 'Подпись к изображению', description: '«Рисунок N — Наименование»' },
];

export const BLOCK_LABELS: Record<BlockType, string> = {
  'heading-1': 'Заголовок 1',
  'heading-2': 'Заголовок 2',
  'heading-3': 'Заголовок 3',
  body: 'Обычный текст',
  'numbered-list': 'Нумерованный список',
  'unordered-list': 'Маркированный список',
  'bibliography-item': 'Список источников',
  'figure-caption': 'Подпись к рисунку',
};

const PARAGRAPH_INDENT_MM = 12.5;

const body: ElementFormat = {
  fontFamily: 'Times New Roman',
  fontSize: 14,
  bold: false,
  italic: false,
  underline: false,
  uppercase: false,
  alignment: 'justify',
  lineSpacing: 1.5,
  spaceBefore: 0,
  spaceAfter: 0,
  indentLeft: 0,
  firstLineIndent: PARAGRAPH_INDENT_MM,
  pageBreakBefore: false,
  autoNumber: false,
};

const heading: ElementFormat = {
  ...body,
  bold: true,
  alignment: 'left',
  spaceBefore: 12,
  spaceAfter: 12,
  autoNumber: true,
};

/** Профиль ГОСТ 7.32-2017: значения из `docs/style-profile-gost-7-32-2017.md`. */
export function gostElements(): Record<StyleElementKey, ElementFormat> {
  return {
    'heading-1': { ...heading, pageBreakBefore: true },
    'heading-2': { ...heading },
    'heading-3': { ...heading },
    body: { ...body },
    'numbered-list': { ...body, autoNumber: true },
    'unordered-list': { ...body },
    'bibliography-item': { ...body, autoNumber: true },
    'figure-caption': {
      ...body,
      alignment: 'center',
      firstLineIndent: 0,
      lineSpacing: 1,
      spaceBefore: 6,
      spaceAfter: 12,
    },
  };
}

export const SYSTEM_STYLE_ID = 'system-gost-7-32-2017';

export const systemStyle: DemoStyle = {
  id: SYSTEM_STYLE_ID,
  name: 'ГОСТ 7.32-2017',
  isSystem: true,
  elements: gostElements(),
  updatedAt: '2026-01-01T00:00:00.000Z',
};

export const FONT_FAMILIES = ['Times New Roman', 'Arial', 'Calibri', 'PT Serif', 'PT Sans'];
export const FONT_SIZES = [10, 11, 12, 13, 14, 16, 18, 20, 24];
export const LINE_SPACINGS = [1, 1.15, 1.5, 2];

export const ALIGNMENT_LABELS = {
  left: 'По левому краю',
  center: 'По центру',
  right: 'По правому краю',
  justify: 'По ширине',
} as const;
