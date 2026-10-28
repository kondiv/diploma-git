// Описывает физические страницы и позиции содержимого, рассчитанные сервером в миллиметрах.
export interface DocumentLineLayout {
  offset: number;
  length: number;
  pageIndex: number;
  topMm: number;
  heightMm: number;
}

export interface DocumentTableRowLayout {
  rowIndex: number;
  pageIndex: number;
  topMm: number;
  heightMm: number;
  repeatedHeaderTopMm: number | null;
  cells: { columnIndex: number; lines: DocumentLineLayout[] }[];
  endPageIndex: number;
}

export interface DocumentBlockLayout {
  blockIndex: number;
  pageIndex: number;
  topMm: number;
  heightMm: number;
  widthMm: number;
  lineHeightMm: number;
  fontFamily: string;
  keepTableTogether: boolean;
  marker: string | null;
  objectWidthMm: number;
  objectHeightMm: number;
  lines: DocumentLineLayout[];
  rows: DocumentTableRowLayout[];
}

export interface DocumentLayout {
  schemaVersion: 1;
  pageWidthMm: number;
  pageHeightMm: number;
  marginTopMm: number;
  marginBottomMm: number;
  marginLeftMm: number;
  marginRightMm: number;
  pageCount: number;
  blocks: DocumentBlockLayout[];
  warnings: string[];
}
