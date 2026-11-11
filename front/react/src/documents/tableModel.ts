import type { DocumentImageData, DocumentTableCellContent, DocumentTableData } from '../api/documents';

/** Путь к ячейке вложенной таблицы: [строка, столбец] на каждом уровне вложенности. */
export type CellPath = [number, number][];

export const MAX_TABLE_DEPTH = 4;
export const MAX_TABLE_CELLS = 2000;
export const MAX_CELL_IMAGES = 20;

const emptyCell = (): DocumentTableCellContent => ({ nestedTable: null, images: [] });

export const newTable = (rows = 2, columns = 2, headerRow = true): DocumentTableData => ({
  rows: Array.from({ length: rows }, () => Array<string>(columns).fill('')),
  headerRow,
});

/** Матрица объектов ячеек; у таблицы без объектов её нет. */
function contentsOf(table: DocumentTableData): DocumentTableCellContent[][] {
  return table.rows.map((row, r) => row.map((_, c) => table.cellContents?.[r]?.[c] ?? emptyCell()));
}

/** Пустые матрицы не отправляются: сервер принимает `null`, а таблица без объектов остаётся прежней формы. */
function compact(table: DocumentTableData): DocumentTableData {
  const used = table.cellContents?.some((row) => row.some((cell) => cell.nestedTable || cell.images.length));
  return used ? table : { ...table, cellContents: null };
}

export function cellCount(table: DocumentTableData | null | undefined): number {
  if (!table) return 0;
  const own = table.rows.length * (table.rows[0]?.length ?? 0);
  return own + (table.cellContents ?? []).flat().reduce((sum, cell) => sum + cellCount(cell.nestedTable), 0);
}

export function tableAt(table: DocumentTableData, path: CellPath): DocumentTableData | null {
  let current: DocumentTableData | null = table;
  for (const [r, c] of path) current = current?.cellContents?.[r]?.[c]?.nestedTable ?? null;
  return current;
}

/** Изменяет таблицу на пути `path` (пустой путь — сама таблица), сохраняя остальные уровни. */
export function updateTableAt(
  table: DocumentTableData,
  path: CellPath,
  update: (target: DocumentTableData) => DocumentTableData | null,
): DocumentTableData {
  if (!path.length) return update(table) ?? table;
  const [[r, c], ...rest] = path;
  const contents = contentsOf(table);
  const cell = contents[r][c];
  const nested = rest.length ? (cell.nestedTable ? updateTableAt(cell.nestedTable, rest, update) : null) : update(cell.nestedTable ?? newTable());
  contents[r][c] = { ...cell, nestedTable: nested };
  return compact({ ...table, cellContents: contents });
}

export function updateCell(
  table: DocumentTableData,
  r: number,
  c: number,
  update: (cell: DocumentTableCellContent) => DocumentTableCellContent,
): DocumentTableData {
  const contents = contentsOf(table);
  contents[r][c] = update(contents[r][c]);
  return compact({ ...table, cellContents: contents });
}

export const setCellText = (table: DocumentTableData, r: number, c: number, text: string): DocumentTableData => ({
  ...table,
  rows: table.rows.map((row, i) => (i === r ? row.map((value, j) => (j === c ? text : value)) : row)),
});

export const addCellImage = (table: DocumentTableData, r: number, c: number, image: DocumentImageData) =>
  updateCell(table, r, c, (cell) => ({ ...cell, images: [...cell.images, image] }));

export const removeCellImage = (table: DocumentTableData, r: number, c: number, index: number) =>
  updateCell(table, r, c, (cell) => ({ ...cell, images: cell.images.filter((_, i) => i !== index) }));

/**
 * Строки и столбцы меняются вместе со всеми параллельными матрицами: объектами ячеек, высотами,
 * оформлением. Ширины столбцов после изменения их числа сбрасываются — сервер требует сумму 100.
 */
export function addRow(table: DocumentTableData): DocumentTableData {
  const columns = table.rows[0].length;
  return {
    ...table,
    rows: [...table.rows, Array<string>(columns).fill('')],
    cellContents: table.cellContents ? [...table.cellContents, Array.from({ length: columns }, emptyCell)] : table.cellContents,
    rowHeightsMm: table.rowHeightsMm ? [...table.rowHeightsMm, 0] : table.rowHeightsMm,
    cellFormatting: table.cellFormatting ? [...table.cellFormatting, [...table.cellFormatting.at(-1)!]] : table.cellFormatting,
  };
}

export function removeLastRow(table: DocumentTableData): DocumentTableData {
  return compact({
    ...table,
    rows: table.rows.slice(0, -1),
    cellContents: table.cellContents?.slice(0, -1),
    rowHeightsMm: table.rowHeightsMm?.slice(0, -1),
    cellFormatting: table.cellFormatting?.slice(0, -1),
  });
}

export function addColumn(table: DocumentTableData): DocumentTableData {
  return {
    ...table,
    rows: table.rows.map((row) => [...row, '']),
    cellContents: table.cellContents?.map((row) => [...row, emptyCell()]),
    columnWidthsPercent: null,
    cellFormatting: table.cellFormatting?.map((row) => [...row, row.at(-1)]),
  };
}

export function removeLastColumn(table: DocumentTableData): DocumentTableData {
  return compact({
    ...table,
    rows: table.rows.map((row) => row.slice(0, -1)),
    cellContents: table.cellContents?.map((row) => row.slice(0, -1)),
    columnWidthsPercent: null,
    cellFormatting: table.cellFormatting?.map((row) => row.slice(0, -1)),
  });
}
