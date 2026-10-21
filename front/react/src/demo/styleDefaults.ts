import type { BlockType, DemoStyle, ElementFormat, StyleElementKey } from './types';

/** Элементы разметки в порядке показа в редакторе стиля и на панели инструментов. */
export const STYLE_ELEMENTS: { key: StyleElementKey; label: string; description: string }[] = [
  { key: 'structural-heading', label: 'Структурный заголовок', description: 'Введение, заключение' },
  { key: 'heading-1', label: 'Заголовок 1 уровня', description: 'Раздел основной части' },
  { key: 'heading-2', label: 'Заголовок 2 уровня', description: 'Подраздел' },
  { key: 'heading-3', label: 'Заголовок 3 уровня', description: 'Пункт с заголовком' },
  { key: 'heading-4', label: 'Заголовок 4 уровня', description: 'Подпункт' },
  { key: 'body', label: 'Обычный текст', description: 'Основной текст работы' },
  { key: 'numbered-list', label: 'Список с нумерацией', description: 'Арабские цифры с точкой' },
  { key: 'unordered-list', label: 'Список без нумерации', description: 'Маркер «•»' },
  { key: 'bibliography-item', label: 'Список источников', description: 'Запись библиографии' },
  { key: 'figure-caption', label: 'Подпись к изображению', description: '«Рисунок N — Наименование»' },
  { key: 'lettered-list', label: 'Буквенный список', description: 'Буквы со скобкой' },
  { key: 'table-caption', label: 'Подпись к таблице', description: '«Таблица N — Наименование»' },
  { key: 'note', label: 'Примечание', description: 'Примечания к тексту' },
  { key: 'appendix-label', label: 'Обозначение приложения', description: 'ПРИЛОЖЕНИЕ А' },
  { key: 'appendix-title', label: 'Название приложения', description: 'Заголовок приложения' },
];

export const BLOCK_LABELS: Record<BlockType, string> = {
  'structural-heading': 'Структурный заголовок',
  'heading-4': 'Заголовок 4',
  'heading-5': 'Заголовок 5',
  'heading-6': 'Заголовок 6',
  'heading-7': 'Заголовок 7',
  'heading-8': 'Заголовок 8',
  'heading-9': 'Заголовок 9',
  table: 'Таблица', image: 'Изображение', footnote: 'Сноска', 'table-of-contents': 'Оглавление', 'page-break': 'Разрыв страницы',
  'lettered-list': 'Буквенный список',
  'table-caption': 'Подпись к таблице',
  note: 'Примечание',
  'appendix-label': 'Обозначение приложения',
  'appendix-title': 'Название приложения',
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
  keepWithNext: true,
  keepLinesTogether: true,
  bold: true,
  alignment: 'left',
  spaceBefore: 12,
  spaceAfter: 12,
  autoNumber: true,
};

/** Профиль ГОСТ 7.32-2017: значения из `docs/style-profile-gost-7-32-2017.md`. */
export function gostElements(): Record<StyleElementKey, ElementFormat> {
  return {
    'structural-heading': { ...heading, uppercase: true, alignment: 'center', firstLineIndent: 0, autoNumber: false, pageBreakBefore: true },
    'heading-4': { ...heading },
    'heading-5': { ...heading },
    'heading-6': { ...heading },
    'heading-7': { ...heading },
    'heading-8': { ...heading },
    'heading-9': { ...heading },
    table: { ...body }, image: { ...body }, footnote: { ...body, fontSize: 10 }, 'table-of-contents': { ...body }, 'page-break': { ...body },
    'lettered-list': { ...body, autoNumber: true },
    'table-caption': { ...body, firstLineIndent: 0, lineSpacing: 1 },
    note: { ...body },
    'appendix-label': { ...heading, alignment: 'center', firstLineIndent: 0, uppercase: true, autoNumber: false },
    'appendix-title': { ...heading, alignment: 'center', firstLineIndent: 0, autoNumber: false },
    'heading-1': { ...heading, pageBreakBefore: true },
    'heading-2': { ...heading },
    'heading-3': { ...heading },
    body: { ...body },
    'numbered-list': { ...body, autoNumber: true, listMarker: '%1.', listNumberFormat: 'Arabic' },
    'unordered-list': { ...body, listMarker: '•', listNumberFormat: 'Bullet' },
    'bibliography-item': { ...body, autoNumber: true, listMarker: '%1.', listNumberFormat: 'Arabic' },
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
  headingNumbering: { enabled: true, maximumDepth: 4, separator: '.', trailingPeriod: true, numberSuffix: ' ' },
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
