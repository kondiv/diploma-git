import type { ServerBlock, ServerBlockType, TextAlignment } from '../api/documents';
import { DocxImportError, readZip, type ZipArchive } from './zip';

/**
 * Импорт DOCX в браузере: содержимое переводится в блоки редактора, а оформление
 * (поля, основной текст, заголовки) — в черновик стиля. Сервер получает обычный PUT содержимого
 * и сам формирует свой DOCX, поэтому всё, что редактор не поддерживает, отбрасывается с предупреждением.
 */

const W = 'http://schemas.openxmlformats.org/wordprocessingml/2006/main';
const R = 'http://schemas.openxmlformats.org/officeDocument/2006/relationships';

const MAX_BLOCKS = 2000;
const MAX_FILE_BYTES = 30 * 1024 * 1024;
const MAX_IMAGE_BYTES = 2 * 1024 * 1024;
const MAX_IMAGES_BASE64 = 12_000_000;
const MAX_CHARACTERS = 2_000_000;
const TWIPS_PER_MM = 1440 / 25.4;
const EMU_PER_MM = 36000;
const CONTENT_WIDTH_MM = 165;

export type LineSpacing = { mode: 'Multiple' | 'Exact' | 'AtLeast'; value: number };

/** Оформление абзаца, найденное в документе. Пустые поля — не удалось определить. */
export interface DetectedParagraph {
  fontFamily?: string;
  fontSizePt?: number;
  bold?: boolean;
  italic?: boolean;
  uppercase?: boolean;
  alignment?: TextAlignment;
  lineSpacing?: LineSpacing;
  firstLineIndentMm?: number;
  leftIndentMm?: number;
  rightIndentMm?: number;
  spaceBeforeMm?: number;
  spaceAfterMm?: number;
}

export interface DetectedPage {
  size: 'A4' | 'A3';
  orientation: 'Portrait' | 'Landscape';
  marginTopMm: number;
  marginRightMm: number;
  marginBottomMm: number;
  marginLeftMm: number;
}

export interface DocxImportResult {
  title: string;
  blocks: ServerBlock[];
  formatting: {
    page: DetectedPage | null;
    body: DetectedParagraph;
    /** Заголовки по уровням 1–4 и структурный заголовок. */
    headings: Partial<
      Record<'StructuralHeading' | 'Heading1' | 'Heading2' | 'Heading3' | 'Heading4', DetectedParagraph>
    >;
  };
  stats: {
    paragraphs: number;
    headings: number;
    listItems: number;
    tables: number;
    images: number;
    footnotes: number;
  };
  warnings: string[];
}

// ---------- XML ----------

const kids = (element: Element | null | undefined, name?: string) =>
  element ? [...element.children].filter((item) => !name || item.localName === name) : [];
const child = (element: Element | null | undefined, name: string) => kids(element, name)[0] ?? null;
const wAttr = (element: Element | null | undefined, name: string) =>
  element ? (element.getAttributeNS(W, name) ?? element.getAttribute(`w:${name}`)) : null;
const descendant = (element: Element, name: string) => element.getElementsByTagNameNS('*', name)[0] ?? null;

function parseXml(text: string) {
  const document = new DOMParser().parseFromString(text, 'application/xml');
  if (document.getElementsByTagName('parsererror').length)
    throw new DocxImportError('Не удалось прочитать содержимое документа.');
  return document;
}

/** Переключатель Word (`<w:b/>`, `<w:b w:val="0"/>`): `undefined`, если не задан. */
function onOff(element: Element | null) {
  if (!element) return undefined;
  const value = wAttr(element, 'val');
  return !(value === '0' || value === 'false' || value === 'off');
}

const twipsToMm = (value: string | null) =>
  value == null || value === '' ? undefined : Math.round((Number(value) / TWIPS_PER_MM) * 10) / 10;

// ---------- Оформление ----------

interface Props extends DetectedParagraph {
  styleName?: string;
  outlineLevel?: number;
  numId?: string;
  ilvl?: number;
}

const merge = (...items: (Props | undefined)[]): Props =>
  Object.assign(
    {},
    ...items.map((item) =>
      Object.fromEntries(Object.entries(item ?? {}).filter(([, value]) => value !== undefined)),
    ),
  );

const ALIGNMENTS: Record<string, TextAlignment> = {
  both: 'Justify',
  distribute: 'Justify',
  center: 'Center',
  right: 'Right',
  end: 'Right',
  left: 'Left',
  start: 'Left',
};

function readParagraphProps(pPr: Element | null): Props {
  if (!pPr) return {};
  const spacing = child(pPr, 'spacing');
  const indent = child(pPr, 'ind');
  const numPr = child(pPr, 'numPr');
  const line = wAttr(spacing, 'line');
  const rule = wAttr(spacing, 'lineRule') ?? 'auto';
  const hanging = twipsToMm(wAttr(indent, 'hanging'));
  const outline = wAttr(child(pPr, 'outlineLvl'), 'val');
  return {
    alignment: ALIGNMENTS[wAttr(child(pPr, 'jc'), 'val') ?? ''],
    lineSpacing: line
      ? rule === 'auto'
        ? { mode: 'Multiple', value: Math.round((Number(line) / 240) * 100) / 100 }
        : { mode: rule === 'exact' ? 'Exact' : 'AtLeast', value: Number(line) / 20 }
      : undefined,
    spaceBeforeMm: twipsToMm(wAttr(spacing, 'before')),
    spaceAfterMm: twipsToMm(wAttr(spacing, 'after')),
    firstLineIndentMm: hanging !== undefined ? -hanging : twipsToMm(wAttr(indent, 'firstLine')),
    leftIndentMm: twipsToMm(wAttr(indent, 'left') ?? wAttr(indent, 'start')),
    rightIndentMm: twipsToMm(wAttr(indent, 'right') ?? wAttr(indent, 'end')),
    outlineLevel: outline != null ? Number(outline) : undefined,
    numId: wAttr(child(numPr, 'numId'), 'val') ?? undefined,
    ilvl: numPr ? Number(wAttr(child(numPr, 'ilvl'), 'val') ?? 0) : undefined,
  };
}

function readRunProps(rPr: Element | null, themeFonts: { major?: string; minor?: string }): Props {
  if (!rPr) return {};
  const fonts = child(rPr, 'rFonts');
  const theme = wAttr(fonts, 'asciiTheme') ?? wAttr(fonts, 'hAnsiTheme');
  const size = wAttr(child(rPr, 'sz'), 'val');
  return {
    fontFamily:
      wAttr(fonts, 'ascii') ??
      wAttr(fonts, 'hAnsi') ??
      (theme ? (theme.startsWith('major') ? themeFonts.major : themeFonts.minor) : undefined),
    fontSizePt: size ? Number(size) / 2 : undefined,
    bold: onOff(child(rPr, 'b')),
    italic: onOff(child(rPr, 'i')),
    uppercase: onOff(child(rPr, 'caps')),
  };
}

interface StyleEntry {
  name: string;
  basedOn?: string;
  paragraph: Props;
  run: Props;
}

/** Стили документа с разрешённым наследованием `basedOn`. */
function readStyles(document: Document | null, themeFonts: { major?: string; minor?: string }) {
  const entries = new Map<string, StyleEntry>();
  let defaultParagraphStyle: string | undefined;
  let defaults: Props = {};
  if (document) {
    const root = document.documentElement;
    const docDefaults = child(root, 'docDefaults');
    defaults = merge(
      readParagraphProps(child(child(docDefaults, 'pPrDefault'), 'pPr')),
      readRunProps(child(child(docDefaults, 'rPrDefault'), 'rPr'), themeFonts),
    );
    for (const style of kids(root, 'style')) {
      if (wAttr(style, 'type') !== 'paragraph') continue;
      const id = wAttr(style, 'styleId') ?? '';
      if (wAttr(style, 'default') === '1') defaultParagraphStyle = id;
      entries.set(id, {
        name: wAttr(child(style, 'name'), 'val') ?? id,
        basedOn: wAttr(child(style, 'basedOn'), 'val') ?? undefined,
        paragraph: readParagraphProps(child(style, 'pPr')),
        run: readRunProps(child(style, 'rPr'), themeFonts),
      });
    }
  }
  const cache = new Map<string, Props>();
  const resolve = (id: string | undefined, depth = 0): Props => {
    const key = id ?? defaultParagraphStyle ?? '';
    const cached = cache.get(key);
    if (cached) return cached;
    const entry = entries.get(key);
    if (!entry || depth > 20) return defaults;
    const result = merge(resolve(entry.basedOn, depth + 1), entry.paragraph, entry.run, {
      styleName: entry.name,
    });
    cache.set(key, result);
    return result;
  };
  return { resolve: (id: string | undefined) => (entries.has(id ?? '') ? resolve(id) : resolve(undefined)) };
}

/** Самое частое значение каждого свойства с весом по длине текста. */
function dominant(samples: { props: Props; weight: number }[]): DetectedParagraph {
  const keys: (keyof DetectedParagraph)[] = [
    'fontFamily',
    'fontSizePt',
    'bold',
    'italic',
    'uppercase',
    'alignment',
    'lineSpacing',
    'firstLineIndentMm',
    'leftIndentMm',
    'rightIndentMm',
    'spaceBeforeMm',
    'spaceAfterMm',
  ];
  const result: DetectedParagraph = {};
  for (const key of keys) {
    const votes = new Map<string, { value: unknown; weight: number }>();
    for (const { props, weight } of samples) {
      const value = props[key];
      if (value === undefined) continue;
      const id = JSON.stringify(value);
      votes.set(id, { value, weight: (votes.get(id)?.weight ?? 0) + weight });
    }
    const best = [...votes.values()].sort((a, b) => b.weight - a.weight)[0];
    if (best) (result as Record<string, unknown>)[key] = best.value;
  }
  return result;
}

// ---------- Содержимое ----------

const STRUCTURAL =
  /^(введение|заключение|содержание|оглавление|реферат|аннотация|abstract|список (использованных |используемых )?(источников|литературы)|библиографический список|термины и определения|определения|обозначения и сокращения|перечень (сокращений|условных обозначений)( и обозначений)?|нормативные ссылки|список исполнителей)$/i;
const BIBLIOGRAPHY = /список.*(источник|литератур)|библиограф/i;
const APPENDIX = /^приложение\s+[А-ЯЁA-Z0-9]{1,3}\b/i;
const TABLE_CAPTION = /^таблица\s+[А-ЯЁA-Z]?[.\d]*\d\s*[–—-]\s*(.+)$/i;
const FIGURE_CAPTION = /^рис(унок|\.)\s+[А-ЯЁA-Z]?[.\d]*\d\s*[–—-]\s*(.+)$/i;
const MANUAL_NUMBER = /^\s*\d{1,3}[.)]\s+/;
/** Номер, набранный в тексте заголовка вручную («1.», «1.2», «II.»): редактор нумерует заголовки сам. */
const HEADING_NUMBER = /^\s*(\d+(\.\d+)*\.?|[IVXLC]+\.)\s+(?=\S)/;
const SAFE_LINK = /^(https?:\/\/|mailto:)/i;

type Run = NonNullable<ServerBlock['runs']>[number];

interface ParagraphContent {
  runs: Run[];
  images: ServerBlock[];
  footnotes: string[];
  pageBreakBefore: boolean;
  pageBreakAfter: boolean;
  firstRun: Element | null;
}

function normalizeRuns(runs: Run[]) {
  const merged: Run[] = [];
  for (const run of runs) {
    const previous = merged.at(-1);
    if (previous && previous.link === run.link && Boolean(previous.bold) === Boolean(run.bold))
      previous.text += run.text;
    else if (run.text) merged.push({ ...run });
  }
  // Пробелы по краям абзаца не несут смысла — срезаем, сохраняя совпадение runs и text.
  while (merged.length && !merged[0].text.trimStart()) merged.shift();
  while (merged.length && !merged.at(-1)!.text.trimEnd()) merged.pop();
  if (merged.length) {
    merged[0].text = merged[0].text.trimStart();
    merged[merged.length - 1].text = merged[merged.length - 1].text.trimEnd();
  }
  const text = merged.map((run) => run.text).join('');
  const formatted = merged.some((run) => run.bold || run.link);
  return {
    text,
    runs:
      formatted && merged.length <= 1000
        ? merged.map((run) => ({ text: run.text, link: run.link, bold: run.bold ? true : null }))
        : null,
  };
}

/** Мелкие правки, после которых ссылка-закладка или пустой формат не сломают проверку сервера. */
function splitLines(runs: Run[]) {
  const lines: Run[][] = [[]];
  for (const run of runs) {
    run.text.split('\n').forEach((part, index) => {
      if (index > 0) lines.push([]);
      if (part) lines.at(-1)!.push({ ...run, text: part });
    });
  }
  return lines;
}

function blockFrom(
  type: ServerBlockType,
  content: { text: string; runs: ServerBlock['runs'] },
  extra: Partial<ServerBlock> = {},
): ServerBlock {
  return {
    type,
    text: content.text.slice(0, 100_000),
    runs: content.text.length > 100_000 ? null : content.runs,
    ...extra,
  };
}

function toBase64(bytes: Uint8Array) {
  let binary = '';
  for (let index = 0; index < bytes.length; index += 0x8000)
    binary += String.fromCharCode(...bytes.subarray(index, index + 0x8000));
  return btoa(binary);
}

export async function importDocx(file: File): Promise<DocxImportResult> {
  if (!/\.docx$/i.test(file.name))
    throw new DocxImportError('Выберите файл в формате .docx (Word 2007 и новее).');
  if (file.size > MAX_FILE_BYTES) throw new DocxImportError('Файл больше 30 МБ.');
  const zip: ZipArchive = readZip(await file.arrayBuffer());
  const documentXml = await zip.text('word/document.xml');
  if (!documentXml) throw new DocxImportError('В файле нет основного текста документа Word.');

  const warnings = new Set<string>();
  const document = parseXml(documentXml);
  const optional = async (name: string) => {
    const text = await zip.text(name);
    return text ? parseXml(text) : null;
  };
  const [stylesXml, numberingXml, relsXml, footnotesXml, themeXml, coreXml] = await Promise.all([
    optional('word/styles.xml'),
    optional('word/numbering.xml'),
    optional('word/_rels/document.xml.rels'),
    optional('word/footnotes.xml'),
    optional('word/theme/theme1.xml'),
    optional('docProps/core.xml'),
  ]);

  const themeFonts = {
    major: themeXml
      ? (descendant(themeXml.documentElement, 'majorFont')
          ?.getElementsByTagNameNS('*', 'latin')[0]
          ?.getAttribute('typeface') ?? undefined)
      : undefined,
    minor: themeXml
      ? (descendant(themeXml.documentElement, 'minorFont')
          ?.getElementsByTagNameNS('*', 'latin')[0]
          ?.getAttribute('typeface') ?? undefined)
      : undefined,
  };
  const styles = readStyles(stylesXml, themeFonts);

  const relationships = new Map<string, { target: string; external: boolean }>();
  for (const rel of relsXml ? [...relsXml.documentElement.children] : []) {
    relationships.set(rel.getAttribute('Id') ?? '', {
      target: rel.getAttribute('Target') ?? '',
      external: rel.getAttribute('TargetMode') === 'External',
    });
  }

  // Формат нумерации уровня: маркер, буквы или цифры.
  const numberFormats = new Map<string, string[]>();
  if (numberingXml) {
    const abstracts = new Map<string, string[]>();
    for (const abstract of kids(numberingXml.documentElement, 'abstractNum')) {
      abstracts.set(
        wAttr(abstract, 'abstractNumId') ?? '',
        kids(abstract, 'lvl').map((level) => wAttr(child(level, 'numFmt'), 'val') ?? 'decimal'),
      );
    }
    for (const num of kids(numberingXml.documentElement, 'num')) {
      numberFormats.set(
        wAttr(num, 'numId') ?? '',
        abstracts.get(wAttr(child(num, 'abstractNumId'), 'val') ?? '') ?? [],
      );
    }
  }

  const footnotes = new Map<string, string>();
  for (const note of footnotesXml ? kids(footnotesXml.documentElement, 'footnote') : []) {
    if (wAttr(note, 'type')) continue;
    const text = [...note.getElementsByTagNameNS(W, 't')]
      .map((node) => node.textContent ?? '')
      .join('')
      .trim();
    if (text) footnotes.set(wAttr(note, 'id') ?? '', text);
  }

  let imagesBase64 = 0;
  const readImage = async (drawing: Element): Promise<ServerBlock | null> => {
    const blip = descendant(drawing, 'blip');
    const id = blip?.getAttributeNS(R, 'embed') ?? blip?.getAttribute('r:embed');
    const target = id ? relationships.get(id)?.target : undefined;
    if (!target) return null;
    const path = target.startsWith('/') ? target.slice(1) : `word/${target.replace(/^\.\//, '')}`;
    const contentType = /\.png$/i.test(path) ? 'image/png' : /\.jpe?g$/i.test(path) ? 'image/jpeg' : null;
    if (!contentType) {
      warnings.add('Пропущены изображения не в формате PNG/JPEG (например, EMF или SVG).');
      return null;
    }
    const bytes = await zip.bytes(path);
    if (!bytes) return null;
    if (bytes.length > MAX_IMAGE_BYTES) {
      warnings.add('Пропущены изображения больше 2 МБ.');
      return null;
    }
    const data = toBase64(bytes);
    if (imagesBase64 + data.length > MAX_IMAGES_BASE64) {
      warnings.add('Часть изображений пропущена: общий размер превышает 9 МБ.');
      return null;
    }
    imagesBase64 += data.length;
    const extent = descendant(drawing, 'extent');
    let width = Number(extent?.getAttribute('cx') ?? 0) / EMU_PER_MM || 120;
    let height = Number(extent?.getAttribute('cy') ?? 0) / EMU_PER_MM || 80;
    if (width > CONTENT_WIDTH_MM) {
      height = (height * CONTENT_WIDTH_MM) / width;
      width = CONTENT_WIDTH_MM;
    }
    const clamp = (value: number) => Math.min(500, Math.max(1, Math.round(value * 10) / 10));
    return {
      type: 'Image',
      text: '',
      image: {
        dataBase64: data,
        contentType,
        altText: (descendant(drawing, 'docPr')?.getAttribute('descr') ?? '').slice(0, 1000),
        widthMm: clamp(width),
        heightMm: clamp(height),
      },
    };
  };

  /** Текст абзаца: ссылки и прямое полужирное начертание сохраняются как runs. */
  const readParagraph = async (paragraph: Element): Promise<ParagraphContent> => {
    const content: ParagraphContent = {
      runs: [],
      images: [],
      footnotes: [],
      pageBreakBefore: false,
      pageBreakAfter: false,
      firstRun: null,
    };
    const walk = async (element: Element, link: string | null) => {
      for (const node of kids(element)) {
        switch (node.localName) {
          case 'r': {
            content.firstRun ??= node;
            const bold = onOff(child(child(node, 'rPr'), 'b')) ?? false;
            for (const part of kids(node)) {
              if (part.localName === 't') content.runs.push({ text: part.textContent ?? '', link, bold });
              else if (part.localName === 'tab' || part.localName === 'cr')
                content.runs.push({ text: ' ', link, bold });
              else if (part.localName === 'noBreakHyphen') content.runs.push({ text: '-', link, bold });
              else if (part.localName === 'br') {
                if (wAttr(part, 'type') === 'page') {
                  if (content.runs.some((run) => run.text.trim())) content.pageBreakAfter = true;
                  else content.pageBreakBefore = true;
                } else content.runs.push({ text: '\n', link, bold });
              } else if (part.localName === 'drawing' || part.localName === 'pict') {
                const image = await readImage(part);
                if (image) content.images.push(image);
                else if (part.localName === 'pict') warnings.add('Пропущены объекты старого формата (VML).');
              } else if (part.localName === 'footnoteReference') {
                const text = footnotes.get(wAttr(part, 'id') ?? '');
                if (text) content.footnotes.push(text);
              }
            }
            break;
          }
          case 'hyperlink': {
            const id = node.getAttributeNS(R, 'id') ?? node.getAttribute('r:id');
            const target = id ? (relationships.get(id)?.target ?? null) : null;
            await walk(node, target && SAFE_LINK.test(target) ? target : null);
            break;
          }
          case 'ins':
          case 'smartTag':
          case 'fldSimple':
          case 'customXml':
          case 'sdtContent':
            await walk(node, link);
            break;
          case 'sdt':
            await walk(child(node, 'sdtContent') ?? node, link);
            break;
          default:
            break;
        }
      }
    };
    await walk(paragraph, null);
    return content;
  };

  const blocks: ServerBlock[] = [];
  const bodySamples: { props: Props; weight: number }[] = [];
  const headingSamples: Record<string, { props: Props; weight: number }[]> = {};
  const stats = { paragraphs: 0, headings: 0, listItems: 0, tables: 0, images: 0, footnotes: 0 };
  let inBibliography = false;
  let tocInserted = false;
  let expectAppendixTitle = false;
  let page: DetectedPage | null = null;
  let characters = 0;

  const push = (block: ServerBlock) => {
    // Заголовки начинают страницу по стилю: явный разрыв перед ними дал бы пустой лист.
    if (
      ['StructuralHeading', 'Heading1', 'AppendixLabel'].includes(block.type) &&
      blocks.at(-1)?.type === 'PageBreak'
    )
      blocks.pop();
    if (blocks.length >= MAX_BLOCKS) {
      warnings.add(`Документ сокращён до ${MAX_BLOCKS} блоков — это предел редактора.`);
      return;
    }
    const size = block.text.length + (block.table?.rows.flat().join('').length ?? 0);
    if (characters + size > MAX_CHARACTERS) {
      warnings.add('Документ сокращён: превышен предел в 2 000 000 символов.');
      return;
    }
    characters += size;
    blocks.push(block);
  };
  const pageBreak = () => {
    const last = blocks.at(-1);
    if (blocks.length && last?.type !== 'PageBreak') push({ type: 'PageBreak', text: '' });
  };
  const insertContents = () => {
    if (tocInserted) return;
    tocInserted = true;
    push({ type: 'TableOfContents', text: '' });
  };

  const handleParagraph = async (paragraph: Element) => {
    const pPr = child(paragraph, 'pPr');
    const direct = readParagraphProps(pPr);
    const styleId = wAttr(child(pPr, 'pStyle'), 'val') ?? undefined;
    const content = await readParagraph(paragraph);
    const props = merge(
      styles.resolve(styleId),
      direct,
      readRunProps(child(content.firstRun, 'rPr'), themeFonts),
    );
    const styleName = (props.styleName ?? '').toLowerCase();
    // Мягкие переносы строк (Shift+Enter): в заголовках и списках — пробел, обычный абзац делится на абзацы.
    const { text, runs } = normalizeRuns(
      content.runs.map((run) => ({ ...run, text: run.text.replace(/\n/g, ' ') })),
    );
    const lines = splitLines(content.runs)
      .map(normalizeRuns)
      .filter((line) => line.text);
    const plain = text.replace(/\s+/g, ' ').replace(/[.:]$/, '').trim();

    if (content.pageBreakBefore || onOff(child(pPr, 'pageBreakBefore'))) pageBreak();
    if (/^(toc|оглавление)\s*\d/.test(styleName)) {
      insertContents();
      return;
    }

    if (text) {
      const headingMatch = /^(heading|заголовок)\s*([1-9])$/.exec(styleName);
      let level = headingMatch
        ? Number(headingMatch[2])
        : props.outlineLevel !== undefined && props.outlineLevel < 9
          ? props.outlineLevel + 1
          : 0;
      const structural = STRUCTURAL.test(plain) && plain.length < 80;
      const simple = { text, runs: level || structural ? null : runs };

      if (structural || styleName === 'title') {
        push(blockFrom('StructuralHeading', simple));
        (headingSamples.StructuralHeading ??= []).push({ props, weight: 1 });
        stats.headings++;
        inBibliography = BIBLIOGRAPHY.test(plain);
        expectAppendixTitle = false;
        if (/^(содержание|оглавление)$/i.test(plain)) insertContents();
      } else if (APPENDIX.test(plain) && plain.length < 120) {
        push(blockFrom('AppendixLabel', simple));
        inBibliography = false;
        expectAppendixTitle = true;
      } else if (level) {
        if (level > 4) {
          warnings.add('Заголовки ниже 4-го уровня импортированы как заголовки 4-го уровня.');
          level = 4;
        }
        const numberless = simple.text.replace(HEADING_NUMBER, '');
        push(
          blockFrom(`Heading${level}` as ServerBlockType, { text: numberless || simple.text, runs: null }),
        );
        (headingSamples[`Heading${level}`] ??= []).push({ props, weight: 1 });
        stats.headings++;
        inBibliography = false;
        expectAppendixTitle = false;
      } else if (expectAppendixTitle) {
        push(blockFrom('AppendixTitle', simple));
        expectAppendixTitle = false;
      } else if (inBibliography) {
        const stripped = text.replace(MANUAL_NUMBER, '');
        push(
          blockFrom(
            'BibliographyItem',
            { text: stripped, runs: stripped === text ? runs : null },
            {
              listId: 'bibliography',
              listLevel: 1,
              listStartAt: blocks.some((block) => block.type === 'BibliographyItem') ? null : 1,
            },
          ),
        );
        stats.listItems++;
      } else if (props.numId && props.numId !== '0') {
        const format = numberFormats.get(props.numId)?.[props.ilvl ?? 0] ?? 'decimal';
        if (format === 'none') {
          push(blockFrom('Paragraph', { text, runs }));
          stats.paragraphs++;
        } else {
          const type: ServerBlockType =
            format === 'bullet'
              ? 'UnorderedList'
              : /letter|russian/i.test(format)
                ? 'LetteredList'
                : 'NumberedList';
          push(
            blockFrom(
              type,
              { text, runs },
              { listId: `docx-${props.numId}`.slice(0, 100), listLevel: Math.min(9, (props.ilvl ?? 0) + 1) },
            ),
          );
          stats.listItems++;
        }
      } else {
        for (const line of lines) push(blockFrom('Paragraph', line));
        stats.paragraphs += lines.length;
        if (text.length > 60) bodySamples.push({ props, weight: text.length });
      }
    }

    for (const image of content.images) {
      push(image);
      stats.images++;
    }
    for (const note of content.footnotes) {
      push({ type: 'Footnote', text: note.slice(0, 100_000) });
      stats.footnotes++;
    }
    if (content.pageBreakAfter) pageBreak();
  };

  const cellText = (cell: Element) =>
    [...cell.getElementsByTagNameNS(W, 'p')]
      .map((paragraph) =>
        [...paragraph.getElementsByTagNameNS(W, 't')]
          .map((node) => node.textContent ?? '')
          .join('')
          .trim(),
      )
      .filter(Boolean)
      .join('\n')
      .slice(0, 10_000);

  const handleTable = (table: Element) => {
    let rows = kids(table, 'tr')
      .map((row) =>
        kids(row, 'tc').flatMap((cell) => {
          const props = child(cell, 'tcPr');
          const merged = wAttr(child(props, 'vMerge'), 'val');
          const text = child(props, 'vMerge') && merged !== 'restart' ? '' : cellText(cell);
          const span = Number(wAttr(child(props, 'gridSpan'), 'val') ?? 1);
          return [text, ...Array<string>(Math.max(0, span - 1)).fill('')];
        }),
      )
      .filter((row) => row.length);
    if (!rows.length) return;
    if (rows.length > 100) {
      warnings.add('Таблицы длиннее 100 строк сокращены.');
      rows = rows.slice(0, 100);
    }
    let columns = Math.max(...rows.map((row) => row.length));
    if (columns > 20) {
      warnings.add('Таблицы шире 20 столбцов сокращены.');
      columns = 20;
    }
    rows = rows.map((row) => [...row, ...Array<string>(columns).fill('')].slice(0, columns));
    const first = child(table, 'tr');
    push({
      type: 'Table',
      text: '',
      table: { rows, headerRow: Boolean(child(child(first, 'trPr'), 'tblHeader')) || rows.length > 1 },
    });
    stats.tables++;
  };

  const walkBody = async (container: Element) => {
    for (const element of kids(container)) {
      if (element.localName === 'p') await handleParagraph(element);
      else if (element.localName === 'tbl') handleTable(element);
      else if (element.localName === 'sdt') {
        const gallery = wAttr(descendant(element, 'docPartGallery'), 'val') ?? '';
        if (/table of contents/i.test(gallery)) insertContents();
        else await walkBody(child(element, 'sdtContent') ?? element);
      } else if (['customXml', 'ins', 'sdtContent'].includes(element.localName)) await walkBody(element);
      else if (element.localName === 'sectPr') page = readPage(element);
    }
  };
  const body = child(document.documentElement, 'body');
  if (!body) throw new DocxImportError('В файле нет основного текста документа Word.');
  await walkBody(body);
  page ??= readPage(descendant(body, 'sectPr'));

  attachCaptions(blocks);
  if (!blocks.some((block) => block.type !== 'PageBreak'))
    throw new DocxImportError('В документе не найдено текста, который можно импортировать.');
  while (blocks.at(-1)?.type === 'PageBreak') blocks.pop();

  const coreTitle = coreXml
    ? [...coreXml.documentElement.children].find((item) => item.localName === 'title')?.textContent?.trim()
    : '';
  const title =
    (coreTitle || file.name.replace(/\.docx$/i, '')).slice(0, 200).trim() || 'Импортированный документ';
  const headings: DocxImportResult['formatting']['headings'] = {};
  for (const [kind, samples] of Object.entries(headingSamples))
    headings[kind as keyof typeof headings] = dominant(samples);

  return {
    title,
    blocks,
    formatting: { page, body: dominant(bodySamples), headings },
    stats,
    warnings: [...warnings],
  };
}

function readPage(sectPr: Element | null): DetectedPage | null {
  const size = child(sectPr, 'pgSz');
  const margins = child(sectPr, 'pgMar');
  if (!size || !margins) return null;
  const width = Number(wAttr(size, 'w') ?? 11906) / TWIPS_PER_MM;
  const height = Number(wAttr(size, 'h') ?? 16838) / TWIPS_PER_MM;
  const long = Math.max(width, height);
  const margin = (name: string) => Math.max(0, Math.min(100, twipsToMm(wAttr(margins, name)) ?? 20));
  return {
    size: long > 380 ? 'A3' : 'A4',
    orientation: width > height ? 'Landscape' : 'Portrait',
    marginTopMm: margin('top'),
    marginRightMm: margin('right'),
    marginBottomMm: margin('bottom'),
    marginLeftMm: margin('left'),
  };
}

/** «Таблица 1 – Название» перед таблицей и «Рисунок 1 – Название» после рисунка становятся подписями объектов. */
function attachCaptions(blocks: ServerBlock[]) {
  for (let index = blocks.length - 1; index >= 0; index--) {
    const block = blocks[index];
    if (block.type !== 'Paragraph') continue;
    const table = TABLE_CAPTION.exec(block.text);
    if (table && blocks[index + 1]?.type === 'Table' && !blocks[index + 1].caption) {
      blocks[index + 1].caption = table[1].trim().slice(0, 1000);
      blocks.splice(index, 1);
      continue;
    }
    const figure = FIGURE_CAPTION.exec(block.text);
    if (figure && blocks[index - 1]?.type === 'Image' && !blocks[index - 1].caption) {
      blocks[index - 1].caption = figure[2].trim().slice(0, 1000);
      blocks.splice(index, 1);
    }
  }
}
