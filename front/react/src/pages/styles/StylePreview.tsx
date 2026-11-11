import { useLayoutEffect, useMemo, useRef, useState } from 'react';
import type {
  DocumentStyle,
  DocumentStyleDefinition,
  ServerBlock,
  ServerBlockType,
  StyleObject,
} from '../../api/documents';
import { pageMetrics } from '../../documents/pageLayout';
import { styleFromServer, toEditorBlocks } from '../../documents/serverModel';
import { BlockEditor, type BlockEditorController } from '../editor/BlockEditor';
import { computeNumbers } from '../editor/numbering';
import styles from './StyleEditorPage.module.css';

/** Образец работы: по блоку на каждый основной элемент оформления. */
const SAMPLE: ServerBlock[] = [
  { type: 'TableOfContents', text: '' },
  { type: 'StructuralHeading', text: 'Введение' },
  {
    type: 'Paragraph',
    text: 'Пример обычного текста. Здесь видны шрифт, начертание, цвет, отступы, межстрочный интервал и выравнивание абзаца.',
  },
  { type: 'Heading1', text: 'Анализ предметной области' },
  { type: 'Heading2', text: 'Постановка задачи' },
  {
    type: 'Paragraph',
    text: 'Подробности приведены в нормативном документе, а перечень задач — ниже.',
    runs: [
      { text: 'Подробности приведены в ', link: null },
      { text: 'нормативном документе', link: 'https://example.org' },
      { text: ', а перечень задач — ниже.', link: null },
    ],
  },
  { type: 'NumberedList', text: 'анализ существующих решений;', listId: 'sample-numbered', listLevel: 1 },
  { type: 'NumberedList', text: 'разработка алгоритма.', listId: 'sample-numbered', listLevel: 1 },
  { type: 'UnorderedList', text: 'первый пункт перечисления;', listId: 'sample-bullets', listLevel: 1 },
  { type: 'UnorderedList', text: 'второй пункт перечисления.', listId: 'sample-bullets', listLevel: 1 },
  {
    type: 'Table',
    text: '',
    caption: 'Сравнение подходов',
    table: {
      rows: [
        ['Подход', 'Оценка'],
        ['Классический', 'Высокая'],
        ['Эвристический', 'Средняя'],
      ],
      headerRow: true,
    },
  },
  { type: 'Footnote', text: 'Текст сноски.' },
  { type: 'StructuralHeading', text: 'Список использованных источников' },
  {
    type: 'BibliographyItem',
    text: 'ГОСТ 7.32-2017. Отчёт о научно-исследовательской работе.',
    listId: 'bibliography',
    listLevel: 1,
    listStartAt: 1,
  },
];

/** Какой блок образца подсвечивать для выбранного раздела редактора. */
const SAMPLE_TYPE_BY_SECTION: Record<string, ServerBlockType> = {
  Body: 'Paragraph',
  StructuralHeading: 'StructuralHeading',
  Heading1: 'Heading1',
  Heading2: 'Heading2',
  NumberedList: 'NumberedList',
  UnorderedList: 'UnorderedList',
  BibliographyItem: 'BibliographyItem',
  Table: 'Table',
  TableCaption: 'Table',
  TableHeader: 'Table',
  TableCell: 'Table',
  Footnote: 'Footnote',
  TocEntry1: 'TableOfContents',
  TocEntry2: 'TableOfContents',
  TocEntry3: 'TableOfContents',
  TocEntry4: 'TableOfContents',
  inlineStyles: 'Paragraph',
};

const MM = 96 / 25.4;
const ROMAN = [
  [10, 'X'],
  [9, 'IX'],
  [5, 'V'],
  [4, 'IV'],
  [1, 'I'],
] as const;

function formatPageNumber(value: number, format: unknown) {
  const roman = () =>
    ROMAN.reduce((result, [size, glyph]) => {
      while (value >= size) {
        result += glyph;
        value -= size;
      }
      return result;
    }, '');
  switch (format) {
    case 'UpperRoman':
      return roman();
    case 'LowerRoman':
      return roman().toLowerCase();
    case 'UpperLetter':
      return String.fromCharCode(64 + value);
    case 'LowerLetter':
      return String.fromCharCode(96 + value);
    default:
      return String(value);
  }
}

const noop = () => undefined;
const NO_COMMENTS = new Set<string>();

/** Колонтитул из `layout.headerFooter`: текст, выравнивание и шрифт. */
function HeaderFooterText({ part }: { part: StyleObject | undefined }) {
  const paragraph = part?.paragraph as StyleObject | undefined;
  if (!part?.enabled || !String(part.text ?? '').trim()) return null;
  return (
    <div
      className={styles.previewRunning}
      style={{
        textAlign: String(part.alignment ?? 'Center').toLowerCase() as 'left',
        fontFamily: String(paragraph?.fontFamily ?? 'Times New Roman'),
        fontSize: `${Number(paragraph?.fontSizePt ?? 10)}pt`,
      }}
    >
      {String(part.text)}
    </div>
  );
}

/**
 * Предпросмотр стиля в реальном времени: тот же рендер блоков, что и в редакторе документа
 * (нумерация, списки, таблица, подписи, оглавление), на одном листе с полями и колонтитулами.
 * Лист без пагинации, поэтому его можно масштабировать под ширину колонки.
 */
export function StylePreview({
  stored,
  definition,
  section,
}: {
  stored: DocumentStyle;
  definition: DocumentStyleDefinition;
  section: string;
}) {
  const style = useMemo(() => styleFromServer({ ...stored, definition }), [stored, definition]);
  const blocks = useMemo(() => toEditorBlocks({ blocks: SAMPLE }), []);
  const numbers = useMemo(() => computeNumbers(blocks, style), [blocks, style]);
  const controllerRef = useRef<BlockEditorController | null>(null);
  const frame = useRef<HTMLDivElement>(null);
  const metrics = pageMetrics(definition);
  const [scale, setScale] = useState(0.5);

  useLayoutEffect(() => {
    const node = frame.current;
    if (!node) return;
    const fit = () => setScale(Math.min(1, (node.clientWidth - 24) / (metrics.width * MM)));
    fit();
    const observer = new ResizeObserver(fit);
    observer.observe(node);
    return () => observer.disconnect();
  }, [metrics.width]);

  const highlightType = SAMPLE_TYPE_BY_SECTION[section];
  const highlightIndex = highlightType ? SAMPLE.findIndex((block) => block.type === highlightType) : -1;
  const headerFooter = definition.layout.headerFooter as StyleObject;
  const numbering = definition.layout.pageNumbering as StyleObject;
  // Образец изображает вторую страницу: на первой номер и особый колонтитул часто скрыты.
  const pageNumber = 2 - Number(numbering.firstNumberedPage ?? 1) + Number(numbering.startAt ?? 1);
  const position = String(numbering.position ?? 'BottomCenter');
  const number = numbering.enabled && pageNumber > 0 && (
    <div
      className={styles.previewRunning}
      style={{
        textAlign: position.endsWith('Left') ? 'left' : position.endsWith('Right') ? 'right' : 'center',
      }}
    >
      {String(numbering.prefix ?? '')}
      {formatPageNumber(pageNumber, numbering.format)}
      {String(numbering.suffix ?? '')}
    </div>
  );

  const running = { paddingLeft: `${metrics.left}mm`, paddingRight: `${metrics.right}mm` };

  return (
    <div ref={frame} className={styles.previewFrame}>
      <div
        className={styles.previewSheet}
        inert
        style={{
          zoom: scale,
          width: `${metrics.width}mm`,
          minHeight: `${metrics.height}mm`,
          padding: `${metrics.top}mm ${metrics.right}mm ${metrics.bottom}mm ${metrics.left}mm`,
        }}
      >
        <div className={styles.previewHeader} style={{ ...running, height: `${metrics.top}mm` }}>
          {position.startsWith('Top') && number}
          <HeaderFooterText part={headerFooter.header as StyleObject} />
        </div>
        <BlockEditor
          blocks={blocks}
          onChange={noop}
          style={style}
          numbers={numbers}
          activeBlockId={null}
          onActiveChange={noop}
          commentedIds={NO_COMMENTS}
          highlightedId={highlightIndex >= 0 ? blocks[highlightIndex].id : null}
          controllerRef={controllerRef}
          readOnly
        />
        <div className={styles.previewFooter} style={{ ...running, height: `${metrics.bottom}mm` }}>
          <HeaderFooterText part={headerFooter.footer as StyleObject} />
          {!position.startsWith('Top') && number}
        </div>
      </div>
    </div>
  );
}
