// Проверяет преобразование оформления и расчёт отображения блоков документа.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import {
  toEditorBlocks,
  toServerContent,
  sliceBlockSource,
  mergeBlockSources,
  styleFromServer,
} from '../src/documents/serverModel';
import { computeNumbers } from '../src/pages/editor/numbering';
import { pageMetrics } from '../src/documents/pageLayout';
import { objectCaptionNumber } from '../src/documents/objectCaptions';
import { documentLineHeightPt, googleDocsLineHeightPt } from '../src/documents/lineMetrics';
import { elementCss } from '../src/demo/styleCss';
import {
  addBibliographySource,
  bibliographySources,
  insertSourceCitation,
  synchronizeBibliography,
} from '../src/documents/bibliography';
import { objectCaptionSeparator } from '../src/documents/objectCaptions';
import { isSupportedLink, replaceBlockLink } from '../src/pages/editor/linkEditing';
import { toLayoutContent } from '../src/documents/layoutContent';
import { changeBlockType } from '../src/documents/changeBlockType';

test('new chapter headings do not inherit subsection numbers after save and reload', () => {
  const blocks = toEditorBlocks({
    blocks: [
      { type: 'Heading1', text: 'Первая глава' },
      { type: 'Heading2', text: 'Вторая глава', displayNumber: '1.2', listLevel: 2 },
      { type: 'Heading2', text: 'Третья глава', displayNumber: '1.3', listLevel: 2 },
    ],
  }).map((block) => changeBlockType(block, 'heading-1'));

  const reloaded = toEditorBlocks(toServerContent(blocks));
  const numbers = computeNumbers(reloaded, styleFromServer(null));
  assert.deepEqual(reloaded.map((block) => numbers.get(block.id)), ['1.', '2.', '3.']);
  assert.ok(reloaded.every((block) => block.source!.type === 'Heading1'));
});

test('changing a paragraph type drops its old number and paragraph override but preserves manual runs', () => {
  const block = toEditorBlocks({ blocks: [{
    type: 'Heading2',
    text: 'Следующая глава',
    displayNumber: '1.2.',
    formatting: { pageBreakBefore: false } as never,
    runs: [{ text: 'Следующая глава', bold: true }],
  }] })[0];
  const changed = changeBlockType(block, 'heading-1');
  const saved = toServerContent([changed]).blocks[0];

  assert.equal(saved.type, 'Heading1');
  assert.equal(saved.displayNumber, null);
  assert.equal(saved.formatting, null);
  assert.equal(saved.runs![0].bold, true);
  assert.equal(block.source!.displayNumber, '1.2.');
});

test('serialization also removes stale type metadata from heading-to-body Enter splits', () => {
  const block = toEditorBlocks({ blocks: [{
    type: 'Heading1', text: 'Текст', displayNumber: '2.',
    runs: [{ text: 'Текст', bold: false }],
  }] })[0];
  const saved = toServerContent([{ ...block, type: 'body' }]).blocks[0];
  assert.equal(saved.type, 'Paragraph');
  assert.equal(saved.displayNumber, null);
  assert.equal(saved.runs![0].bold, false);
});

test('layout omits image bytes without changing the saved image or its geometry', () => {
  const blocks = toEditorBlocks({
    blocks: [{
      type: 'Image',
      text: '',
      image: {
        dataBase64: 'original-image-bytes',
        contentType: 'image/png',
        altText: 'Схема',
        widthMm: 100,
        heightMm: 80,
      },
    }],
  });
  const layout = toLayoutContent(blocks);
  const saved = toServerContent(blocks);

  assert.equal(layout.blocks[0].image!.dataBase64, '');
  assert.equal(layout.blocks[0].image!.widthMm, 100);
  assert.equal(layout.blocks[0].image!.heightMm, 80);
  assert.equal(saved.blocks[0].image!.dataBase64, 'original-image-bytes');
});

test('editing a link across runs preserves surrounding links, text and manual bold', () => {
  const block = toEditorBlocks({
    blocks: [
      {
        type: 'Paragraph',
        text: 'До ссылка после',
        runs: [
          { text: 'До ', link: 'https://before.example', bold: false },
          { text: 'ссыл', link: null, bold: true },
          { text: 'ка после', link: 'https://after.example', bold: null },
        ],
      },
    ],
  })[0];
  const changed = replaceBlockLink(block, 3, 6, '#target');
  assert.equal(changed.text, block.text);
  assert.equal(changed.source!.runs!.map((run) => run.text).join(''), block.text);
  assert.deepEqual(
    changed.source!.runs!.map((run) => [run.text, run.link, run.bold]),
    [
      ['До ', 'https://before.example', false],
      ['ссыл', '#target', true],
      ['ка', '#target', null],
      [' после', 'https://after.example', null],
    ],
  );
  const removed = replaceBlockLink(changed, 3, 6, null);
  assert.ok(removed.source!.runs!.slice(1, 3).every((run) => run.link === null));
});

test('link editing retains the supported schemes and bookmark restrictions', () => {
  for (const link of ['https://example.org', 'http://example.org', 'mailto:test@example.org', '#source_1']) {
    assert.equal(isSupportedLink(link), true);
  }
  for (const link of ['javascript:alert(1)', 'data:text/plain,test', '/relative', '#invalid bookmark']) {
    assert.equal(isSupportedLink(link), false);
  }
});

test('repeated citations share a bookmark and retain formatting after serialization', () => {
  const base = toEditorBlocks({
    blocks: [{ type: 'Paragraph', text: 'Текст [ после', runs: [{ text: 'Текст [ после', bold: true }] }],
  });
  const added = addBibliographySource(base, 'Автор. Первая книга. 2026.');
  let cited = insertSourceCitation(added.blocks, base[0].id, 6, added.sourceId);
  assert.equal(cited[0].text, 'Текст [1] после');
  assert.equal(cited[0].source!.runs![1].bold, true);
  const anchor = cited[0].source!.runs![1].link;
  const another = toEditorBlocks({ blocks: [{ type: 'Paragraph', text: 'Повтор [' }] })[0];
  cited = insertSourceCitation([another, ...cited], another.id, 7, added.sourceId);
  assert.equal(cited[0].source!.runs!.at(-1)!.link, anchor);
  const reopened = toEditorBlocks(toServerContent(cited));
  assert.equal(bibliographySources(reopened).length, 1);
  assert.equal(`#${bibliographySources(reopened)[0].bookmark}`, anchor);
});

test('source order updates citation numbers and existing bibliography section is reused', () => {
  const base = toEditorBlocks({
    blocks: [
      { type: 'Paragraph', text: 'Текст [' },
      { type: 'StructuralHeading', text: 'Список использованных источников' },
      { type: 'Paragraph', text: '' },
      { type: 'StructuralHeading', text: 'Приложение' },
    ],
  });
  const first = addBibliographySource(base, 'Первый источник');
  const second = addBibliographySource(first.blocks, 'Второй источник');
  const cited = insertSourceCitation(second.blocks, base[0].id, 6, second.sourceId);
  assert.equal(cited[0].text, 'Текст [2]');
  assert.deepEqual(
    cited.map((block) => block.type),
    ['body', 'structural-heading', 'bibliography-item', 'bibliography-item', 'structural-heading'],
  );
  const reordered = synchronizeBibliography([cited[0], cited[1], cited[3], cited[2], cited[4]]);
  assert.equal(reordered[0].text, 'Текст [1]');
  assert.equal(reordered[0].source!.runs!.at(-1)!.link, cited[0].source!.runs!.at(-1)!.link);
});

test('legacy caption dash and bullet separators use a short hyphen', () => {
  for (const separator of [undefined, ' — ', ' – ', '•', '-'])
    assert.equal(objectCaptionSeparator(separator), ' - ');
  assert.equal(objectCaptionSeparator(': '), ': ');
});

test('typing after a citation does not extend its hyperlink to ordinary text', () => {
  const blocks = toEditorBlocks({
    blocks: [
      {
        type: 'Paragraph',
        text: '[1] обычный текст',
        runs: [{ text: '[1] обычный текст', link: '#source_a' }],
      },
      { type: 'BibliographyItem', text: 'Книга', bookmark: 'source_a' },
    ],
  });
  const result = synchronizeBibliography(blocks);
  assert.deepEqual(
    result[0].source!.runs!.map((run) => [run.text, run.link]),
    [
      ['[1]', '#source_a'],
      [' обычный текст', null],
    ],
  );
});

test('OOXML multiple spacing uses the font line box measured in Google Docs', () => {
  assert.ok(Math.abs(documentLineHeightPt('Times New Roman', 14, 1.5) - 24.14794921875) < 0.0001);
  assert.equal(documentLineHeightPt('Calibri', 12, 1), 14.6484375);
  const format = styleFromServer(null).elements.body;
  assert.equal(elementCss(format).lineHeight, '24.14794921875pt');
  assert.equal(elementCss({ ...format, lineHeightPt: 20 }).lineHeight, '20pt');
});

test('point intervals use the same quantized auto interval in screen and DOCX', () => {
  assert.ok(
    Math.abs(googleDocsLineHeightPt('Calibri', 11, { mode: 'Exact', value: 18 }) - 18.015543619791668) <
      0.0001,
  );
  assert.equal(
    googleDocsLineHeightPt('Calibri', 11, { mode: 'AtLeast', value: 8 }),
    documentLineHeightPt('Calibri', 11, 1),
  );
  assert.equal(
    googleDocsLineHeightPt('Calibri', 11, { mode: 'AtLeast', value: 18 }),
    googleDocsLineHeightPt('Calibri', 11, { mode: 'Exact', value: 18 }),
  );
  assert.ok(
    Math.abs(
      googleDocsLineHeightPt('Calibri', 11, { mode: 'Multiple', value: 1.15 }) -
        documentLineHeightPt('Calibri', 11, 1.15),
    ) < 0.0001,
  );
});

const linked = () =>
  toEditorBlocks({
    blocks: [
      {
        type: 'Paragraph',
        text: 'До ссылка после',
        runs: [
          { text: 'До ', link: null },
          { text: 'ссылка', link: 'https://example.org' },
          { text: ' после', link: null },
        ],
      },
    ],
  })[0];

test('table, image, footnote and level nine heading preserve their payloads', () => {
  const content = {
    blocks: [
      {
        type: 'Table' as const,
        text: '',
        caption: 'Результаты',
        captionPrefix: 'Таблица 17',
        table: {
          rows: [
            ['A', 'B'],
            ['Текст', 'Значение'],
          ],
          headerRow: true,
        },
      },
      {
        type: 'Image' as const,
        text: '',
        image: { dataBase64: 'abc', contentType: 'image/png', altText: 'Схема', widthMm: 100, heightMm: 50 },
      },
      { type: 'Footnote' as const, text: 'Источник' },
      { type: 'Heading9' as const, text: 'Уровень девять' },
      { type: 'TableOfContents' as const, text: '' },
      { type: 'PageBreak' as const, text: '' },
    ],
  };
  const saved = toServerContent(toEditorBlocks(content));
  assert.deepEqual(
    saved.blocks.map((block) => block.type),
    content.blocks.map((block) => block.type),
  );
  assert.deepEqual(saved.blocks[0].table, content.blocks[0].table);
  assert.equal(saved.blocks[0].caption, 'Результаты');
  assert.equal(saved.blocks[0].captionPrefix, 'Таблица 17');
  assert.deepEqual(saved.blocks[1].image, content.blocks[1].image);
});

test('default A4 page has a fixed 165 mm text width independent of viewport', () => {
  const metrics = pageMetrics();
  assert.equal(metrics.width, 210);
  assert.equal(metrics.height, 297);
  assert.equal(metrics.width - metrics.left - metrics.right, 165);
  assert.equal(metrics.height - metrics.top - metrics.bottom, 257);
});

test('caption counters restart by chapter and do not count unsigned objects', () => {
  const blocks = toEditorBlocks({
    blocks: [
      { type: 'Heading1', text: 'Глава первая' },
      { type: 'Image', text: '', caption: 'Первый' },
      { type: 'Image', text: '' },
      { type: 'Heading1', text: 'Глава вторая' },
      { type: 'Image', text: '', caption: 'Второй' },
    ],
  });
  const counter = { startAt: 1, scope: 'WithinSection', separator: '.' };
  assert.equal(objectCaptionNumber(blocks, blocks[1].id, counter), '1.1');
  assert.equal(objectCaptionNumber(blocks, blocks[2].id, counter), '1.2');
  assert.equal(objectCaptionNumber(blocks, blocks[4].id, counter), '2.1');
  assert.equal(objectCaptionNumber(blocks, blocks[4].id, { startAt: 1, scope: 'Continuous' }), '2');
});

test('all nine heading levels participate in hierarchical numbering', () => {
  const style = styleFromServer(null);
  style.headingNumbering!.maximumDepth = 9;
  const blocks = toEditorBlocks({
    blocks: Array.from({ length: 9 }, (_, i) => ({
      type: `Heading${i + 1}` as 'Heading1',
      text: `Уровень ${i + 1}`,
    })),
  });
  const numbers = computeNumbers(blocks, style);
  assert.equal(numbers.get(blocks[8].id), '1.1.1.1.1.1.1.1.1.');
});

test('manual bold and explicit regular text survive edits, splitting and merging', () => {
  const [block] = toEditorBlocks({
    blocks: [
      {
        type: 'Paragraph',
        text: 'До жирный после',
        runs: [
          { text: 'До ', link: null, bold: false },
          { text: 'жирный', link: 'https://example.org', bold: true },
          { text: ' после', link: null, bold: null },
        ],
      },
    ],
  });
  block.text = 'До жирненький после';
  const saved = toServerContent([block]).blocks[0];
  assert.equal(saved.runs?.map((run) => run.text).join(''), saved.text);
  assert.equal(saved.runs?.find((run) => run.link)?.bold, true);
  assert.equal(saved.runs?.[0].bold, false);
  const [left, right] = toEditorBlocks({
    blocks: [sliceBlockSource(block, 0, 6), sliceBlockSource(block, 6, block.text.length)],
  });
  const merged = mergeBlockSources(left, right);
  assert.equal(merged.text, block.text);
  assert.equal(
    merged.runs
      ?.filter((run) => run.bold)
      .map((run) => run.text)
      .join(''),
    'жирненький',
  );
});

test('insertion into a hyperlink retains surrounding links and text', () => {
  const block = linked();
  block.text = 'До ссылочка после';
  const saved = toServerContent([block]).blocks[0];
  assert.equal(saved.runs?.map((run) => run.text).join(''), saved.text);
  assert.equal(
    saved.runs
      ?.filter((run) => run.link)
      .map((run) => run.text)
      .join(''),
    'ссылочка',
  );
});

test('splitting and merging paragraphs preserve hyperlink fragments', () => {
  const block = linked();
  const left = sliceBlockSource(block, 0, 6);
  const right = sliceBlockSource(block, 6, block.text.length);
  assert.equal(left.runs?.map((run) => run.text).join(''), left.text);
  assert.equal(right.runs?.map((run) => run.text).join(''), right.text);
  const [a, b] = toEditorBlocks({ blocks: [left, right] });
  const merged = mergeBlockSources(a, b);
  assert.equal(merged.text, block.text);
  assert.equal(
    merged.runs
      ?.filter((run) => run.link)
      .map((run) => run.text)
      .join(''),
    'ссылка',
  );
});

test('changing list item to a paragraph removes list-only metadata', () => {
  const block = toEditorBlocks({
    blocks: [{ type: 'NumberedList', text: 'Пункт', listId: 'a', listLevel: 2, listStartAt: 5 }],
  })[0];
  block.type = 'body';
  const saved = toServerContent([block]).blocks[0];
  assert.equal(saved.listId, null);
  assert.equal(saved.listLevel, null);
  assert.equal(saved.listStartAt, null);
});

test('semantic headings and every supported textual block keep their type', () => {
  for (const type of [
    'StructuralHeading',
    'Heading1',
    'Heading2',
    'Heading3',
    'Heading4',
    'NumberedList',
    'LetteredList',
    'UnorderedList',
    'BibliographyItem',
    'Note',
    'FigureCaption',
    'TableCaption',
    'AppendixLabel',
    'AppendixTitle',
  ] as const) {
    const saved = toServerContent(toEditorBlocks({ blocks: [{ type, text: 'ТЕКСТ' }] })).blocks[0];
    assert.equal(saved.type, type);
  }
});

test('list preview uses the stored numbering format, restart and marker', () => {
  const style = styleFromServer(null);
  style.elements['numbered-list'].listNumberFormat = 'UpperRoman';
  style.elements['numbered-list'].listMarker = '%1.';
  const blocks = toEditorBlocks({
    blocks: [
      { type: 'NumberedList', text: 'Пункт', listId: 'a', listStartAt: 5 },
      { type: 'NumberedList', text: 'Следующий', listId: 'a' },
    ],
  });
  const numbers = computeNumbers(blocks, style);
  assert.equal(numbers.get(blocks[0].id), 'V.');
  assert.equal(numbers.get(blocks[1].id), 'VI.');
});

test('default preview shows numbered headings with periods and decimal list markers', () => {
  const style = styleFromServer(null);
  const blocks = toEditorBlocks({
    blocks: [
      { type: 'StructuralHeading', text: 'ВВЕДЕНИЕ' },
      { type: 'Heading1', text: 'ТЕОРЕТИЧЕСКАЯ ЧАСТЬ' },
      { type: 'Heading2', text: 'Подраздел' },
      { type: 'Heading3', text: 'Пункт' },
      { type: 'NumberedList', text: 'Первый' },
      { type: 'NumberedList', text: 'Второй' },
      { type: 'UnorderedList', text: 'Маркер' },
      { type: 'Heading1', text: 'ПРАКТИЧЕСКАЯ ЧАСТЬ' },
      { type: 'Heading2', text: 'Другой подраздел' },
    ],
  });
  const numbers = computeNumbers(blocks, style);
  assert.deepEqual(
    blocks.map((block) => numbers.get(block.id)),
    [undefined, '1.', '1.1.', '1.1.1.', '1.', '2.', '•', '2.', '2.1.'],
  );
  assert.equal(toServerContent(blocks).blocks[1].text, 'ТЕОРЕТИЧЕСКАЯ ЧАСТЬ');
});

test('preview respects heading rule overrides and separates numbering of different list kinds', () => {
  const style = styleFromServer(null);
  style.headingNumbering = {
    enabled: true,
    maximumDepth: 2,
    separator: '-',
    trailingPeriod: false,
    numberSuffix: ' ',
  };
  const blocks = toEditorBlocks({
    blocks: [
      { type: 'Heading2', text: 'Нет родителя' },
      { type: 'Heading1', text: 'ВВЕДЕНИЕ' },
      { type: 'Heading1', text: 'Раздел' },
      { type: 'Heading2', text: 'Подраздел' },
      { type: 'Heading3', text: 'Вне глубины' },
      { type: 'NumberedList', text: 'Один', listId: 'shared' },
      { type: 'UnorderedList', text: 'Маркер', listId: 'shared' },
      { type: 'NumberedList', text: 'Два', listId: 'shared' },
    ],
  });
  assert.deepEqual(
    blocks.map((block) => computeNumbers(blocks, style).get(block.id)),
    [undefined, undefined, '1', '1-1', undefined, '1.', '•', '2.'],
  );
});

// Imported formatting is a projection of the original DOCX, not a replacement profile.
test('imported paragraph and run formatting survive editing and transport', () => {
  const original = toEditorBlocks({
    blocks: [
      {
        type: 'Paragraph',
        text: 'original',
        sourceId: 'a'.repeat(32),
        formatting: { fontFamily: 'Consolas', fontSizePt: 10 } as never,
        runs: [
          {
            text: 'original',
            bold: false,
            sourceRunId: 4,
            formatting: { fontFamily: 'Arial', fontSizePt: 12 } as never,
          },
        ],
      },
    ],
  });
  const edited = toServerContent([{ ...original[0], text: 'original text' }]).blocks[0];
  assert.equal(edited.sourceId, 'a'.repeat(32));
  assert.equal(edited.formatting!.fontFamily, 'Consolas');
  assert.ok(edited.runs!.every((run) => run.sourceRunId === 4 && run.formatting?.fontFamily === 'Arial'));
  assert.equal(edited.runs!.map((run) => run.text).join(''), 'original text');
});

test('imported page dimensions use the actual Letter page rather than A4', () => {
  const dimensions = pageMetrics({
    layout: {
      page: {
        widthMm: 215.9,
        heightMm: 279.4,
        marginLeftMm: 20,
        marginRightMm: 15,
        marginTopMm: 12,
        marginBottomMm: 10,
      },
    },
  } as never);
  assert.equal(dimensions.width, 215.9);
  assert.equal(dimensions.height, 279.4);
  assert.equal(dimensions.left, 20);
});

test('imported list markers retain their native starting number and delimiter', () => {
  const blocks = toEditorBlocks({ blocks: [{ type: 'NumberedList', text: 'third', displayNumber: '3)' }] });
  assert.equal(computeNumbers(blocks, styleFromServer(null)).get(blocks[0].id), '3)');
});
