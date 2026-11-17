import type { DocumentStyle, ParagraphStyleDefinition } from '../api/documents';
import type { DemoStyle, ElementFormat, StyleElementKey } from '../demo/types';
import { gostElements, systemStyle } from '../demo/styleDefaults';
import { googleDocsLineHeightPt } from './lineMetrics';
import { SERVER_BLOCK_TYPE_BY_EDITOR_TYPE } from './blockTypes';
import { mmToPt } from './units';

function formatFromServer(paragraph: ParagraphStyleDefinition, base: ElementFormat): ElementFormat {
  const spacing = paragraph.lineSpacing;
  const lineSpacing = spacing.mode === 'Multiple'
    ? spacing.value
    : spacing.value / paragraph.fontSizePt;

  return {
    ...base,
    fontFamily: paragraph.fontFamily,
    fontSize: Math.round(paragraph.fontSizePt * 2) / 2,
    bold: paragraph.bold,
    italic: paragraph.italic,
    underline: paragraph.underline,
    uppercase: paragraph.textTransform === 'Uppercase',
    autoNumber: false,
    alignment: paragraph.alignment.toLowerCase() as ElementFormat['alignment'],
    lineSpacing,
    lineHeightPt: googleDocsLineHeightPt(paragraph.fontFamily, paragraph.fontSizePt, spacing),
    spaceBefore: mmToPt(paragraph.spaceBeforeMm),
    spaceAfter: mmToPt(paragraph.spaceAfterMm),
    indentLeft: paragraph.leftIndentMm,
    indentRight: paragraph.rightIndentMm,
    firstLineIndent: paragraph.firstLineIndentMm,
    pageBreakBefore: paragraph.pageBreakBefore,
    keepWithNext: paragraph.keepWithNext,
    keepLinesTogether: paragraph.keepLinesTogether,
    widowControl: paragraph.widowControl,
    color: paragraph.color,
    strikeThrough: paragraph.strikeThrough,
    characterSpacingPt: paragraph.characterSpacingPt,
    characterScalePercent: paragraph.characterScalePercent,
  };
}

function semanticKindForElement(key: StyleElementKey) {
  if (key === 'image') return 'Figure';
  if (key === 'table-of-contents') return 'TocEntry1';

  const blockType = SERVER_BLOCK_TYPE_BY_EDITOR_TYPE[key];
  return blockType === 'Paragraph' ? 'Body' : blockType;
}

function findBlockStyle(style: DocumentStyle, kind: string) {
  return style.definition.blockStyles.styles.find(item => item.kind === kind);
}

export function styleFromServer(style: DocumentStyle | null): DemoStyle {
  if (!style) return structuredClone(systemStyle);

  const defaults = gostElements();
  const elements = structuredClone(defaults);

  for (const key of Object.keys(elements) as StyleElementKey[]) {
    elements[key].autoNumber = false;
    const definition = findBlockStyle(style, semanticKindForElement(key));
    if (!definition) continue;

    const format = formatFromServer(definition.paragraph, defaults[key]);
    if (key.startsWith('heading-')) {
      const headingRules = style.definition.rules.headingNumbering as { enabled?: boolean } | undefined;
      format.autoNumber = Boolean(headingRules?.enabled);
    }
    if (definition.list) {
      format.listMarker = definition.list.marker;
      format.indentLeft = definition.list.leftIndentMm;
      format.firstLineIndent = -definition.list.hangingIndentMm;
      format.listLevelIndentStepMm = definition.list.levelIndentStepMm ?? 6.25;
      format.listNumberFormat = definition.list.numberFormat;
      format.includeParentNumbers = definition.list.includeParentNumbers;
      format.autoNumber = definition.list.numberFormat !== 'Bullet';
    }
    elements[key] = format;
  }

  return {
    ...systemStyle,
    id: style.id ?? systemStyle.id,
    name: style.name ?? systemStyle.name,
    isSystem: style.isSystem ?? true,
    elements,
    captions: {
      table: findBlockStyle(style, 'TableCaption')?.caption,
      image: findBlockStyle(style, 'FigureCaption')?.caption,
    },
    table: {
      cell: formatFromServer(findBlockStyle(style, 'TableCell')!.paragraph, defaults.body),
      header: formatFromServer(findBlockStyle(style, 'TableHeader')!.paragraph, defaults.body),
      borderWidthPt: 0.5,
      borderColor: '#000000',
      cellPaddingMm: 2,
      widthPercent: 100,
      ...findBlockStyle(style, 'Table')?.table,
    },
    headingNumbering: style.definition.rules.headingNumbering as unknown as DemoStyle['headingNumbering'],
    tableOfContents: style.definition.rules.tableOfContents as unknown as DemoStyle['tableOfContents'],
  };
}
