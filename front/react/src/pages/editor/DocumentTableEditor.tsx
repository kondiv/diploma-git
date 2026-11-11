import { useRef, useState, type ChangeEvent, type CSSProperties, type PointerEvent as ReactPointerEvent } from 'react';
import type { DocumentTableData } from '../../api/documents';
import { elementCss } from '../../demo/styleCss';
import type { DemoStyle } from '../../demo/types';
import {
  MAX_CELL_IMAGES,
  MAX_TABLE_CELLS,
  MAX_TABLE_DEPTH,
  addCellImage,
  addColumn,
  addRow,
  cellCount,
  newTable,
  removeCellImage,
  removeLastColumn,
  removeLastRow,
  setCellText,
  tableAt,
  updateTableAt,
  type CellPath,
} from '../../documents/tableModel';
import { AutoSizeTextarea } from './AutoSizeTextarea';
import type { DocumentObjectEditorProps } from './DocumentObjectEditorProps';
import { readImageBlock } from './imageImport';

const CELL_INPUT_STYLE: CSSProperties = {
  display: 'block',
  boxSizing: 'border-box',
  width: '100%',
  resize: 'none',
  font: 'inherit',
  lineHeight: 'inherit',
  textAlign: 'inherit',
  textIndent: 'inherit',
  color: 'inherit',
  background: 'transparent',
  overflowWrap: 'anywhere',
  padding: 0,
  border: 0,
  borderRadius: 0,
};

/** Рисунок в ячейке по умолчанию не шире типичной колонки; размер можно поменять в Word после выгрузки. */
const CELL_IMAGE_WIDTH_MM = 40;

interface TableViewProps {
  table: DocumentTableData;
  path: CellPath;
  documentStyle: DemoStyle;
  readOnly: boolean;
  active: CellPath | null;
  onFocusCell: (path: CellPath) => void;
  onChangeTable: (path: CellPath, update: (table: DocumentTableData) => DocumentTableData | null) => void;
}

const MM = 96 / 25.4;
/** Самый узкий столбец при перетаскивании границы, процент ширины таблицы. */
const MIN_COLUMN_PERCENT = 5;

/** Ширины столбцов: из таблицы или поровну. Сумма — ровно 100, как требует сервер. */
function columnWidths(table: DocumentTableData): number[] {
  const count = table.rows[0].length;
  const stored = table.columnWidthsPercent;
  return stored && stored.length === count ? stored : Array<number>(count).fill(100 / count);
}

function normalizedWidths(widths: number[]): number[] {
  const rounded = widths.map((width) => Math.round(width * 100) / 100);
  rounded[rounded.length - 1] = Math.round((100 - rounded.slice(0, -1).reduce((sum, width) => sum + width, 0)) * 100) / 100;
  return rounded;
}

/** Перетаскивание с захватом указателя: `onMove` получает смещение, `onEnd` — после отпускания. */
function dragPointer(event: ReactPointerEvent<HTMLElement>, onMove: (dx: number, dy: number) => void, onEnd: () => void) {
  event.preventDefault();
  event.stopPropagation();
  const handle = event.currentTarget;
  const startX = event.clientX;
  const startY = event.clientY;
  handle.setPointerCapture(event.pointerId);
  const move = (next: PointerEvent) => onMove(next.clientX - startX, next.clientY - startY);
  const end = () => {
    handle.removeEventListener('pointermove', move);
    handle.removeEventListener('pointerup', end);
    handle.removeEventListener('pointercancel', end);
    onEnd();
  };
  handle.addEventListener('pointermove', move);
  handle.addEventListener('pointerup', end);
  handle.addEventListener('pointercancel', end);
}

const samePath = (a: CellPath | null, b: CellPath) =>
  Boolean(a) && a!.length === b.length && a!.every(([r, c], i) => r === b[i][0] && c === b[i][1]);

/** Таблица любого уровня вложенности: текст ячеек, затем рисунки и вложенная таблица. */
function TableView({ table, path, documentStyle, readOnly, active, onFocusCell, onChangeTable }: TableViewProps) {
  const cellStyle: CSSProperties = {
    border: `${documentStyle.table?.borderWidthPt ?? 0.5}pt solid ${documentStyle.table?.borderColor ?? '#000'}`,
    padding: `${documentStyle.table?.cellPaddingMm ?? 2}mm`,
    verticalAlign: 'top',
    overflowWrap: 'anywhere',
  };
  const paragraphStyle = (rowIndex: number) => {
    const format = rowIndex === 0 && table.headerRow ? documentStyle.table?.header : documentStyle.table?.cell;
    const fallback = { ...documentStyle.elements.body, fontSize: 12, lineSpacing: 1 };
    return { ...elementCss(format ?? fallback), minWidth: 0 };
  };
  // Пока граница перетаскивается, размеры показываются из черновика; в документ они попадают при отпускании.
  const tableRef = useRef<HTMLTableElement>(null);
  const [draftWidths, setDraftWidths] = useState<number[] | null>(null);
  const [draftRow, setDraftRow] = useState<{ row: number; heightMm: number } | null>(null);
  const widths = draftWidths ?? (table.columnWidthsPercent?.length === table.rows[0].length ? table.columnWidthsPercent : null);
  const rowHeight = (r: number) => (draftRow?.row === r ? draftRow.heightMm : table.rowHeightsMm?.[r] ?? 0);

  const resizeColumn = (event: ReactPointerEvent<HTMLElement>, c: number) => {
    const tableWidth = tableRef.current?.getBoundingClientRect().width ?? 1;
    const start = columnWidths(table);
    let latest = start;
    dragPointer(event, (dx) => {
      const pair = start[c] + start[c + 1];
      const left = Math.min(Math.max(start[c] + (dx / tableWidth) * 100, MIN_COLUMN_PERCENT), pair - MIN_COLUMN_PERCENT);
      latest = start.map((width, index) => (index === c ? left : index === c + 1 ? pair - left : width));
      setDraftWidths(latest);
    }, () => {
      setDraftWidths(null);
      if (latest !== start) onChangeTable(path, (current) => ({ ...current, columnWidthsPercent: normalizedWidths(latest) }));
    });
  };

  const resizeRow = (event: ReactPointerEvent<HTMLElement>, r: number) => {
    const startPx = event.currentTarget.closest('tr')?.getBoundingClientRect().height ?? 0;
    let latest: number | null = null;
    dragPointer(event, (_dx, dy) => {
      latest = Math.min(500, Math.max(4, Math.round(((startPx + dy) / MM) * 10) / 10));
      setDraftRow({ row: r, heightMm: latest });
    }, () => {
      setDraftRow(null);
      const height = latest;
      if (height === null) return;
      onChangeTable(path, (current) => ({
        ...current,
        rowHeightsMm: (current.rowHeightsMm?.length === current.rows.length ? current.rowHeightsMm : current.rows.map(() => 0))
          .map((value, index) => (index === r ? height : value)),
      }));
    });
  };

  return (
    <table
      ref={tableRef}
      data-table-depth={path.length}
      style={{
        borderCollapse: 'collapse',
        width: path.length ? '100%' : `${documentStyle.table?.widthPercent ?? 100}%`,
        tableLayout: 'fixed',
        marginTop: path.length ? '2mm' : undefined,
      }}
    >
      {widths && (
        <colgroup>{widths.map((width, index) => <col key={index} style={{ width: `${width}%` }} />)}</colgroup>
      )}
      <tbody>
        {table.rows.map((row, r) => (
          <tr key={r} style={rowHeight(r) ? { height: `${rowHeight(r)}mm` } : undefined}>
            {row.map((text, c) => {
              const cellPath: CellPath = [...path, [r, c]];
              const contents = table.cellContents?.[r]?.[c];
              return (
                <td key={c} style={cellStyle} data-active-cell={samePath(active, cellPath) || undefined}>
                  {/* Границы ячеек тянутся мышью, как в Google Docs: правая — ширина столбцов, нижняя — высота строки. */}
                  {!readOnly && c < row.length - 1 && (
                    <span data-col-resize aria-hidden="true" title="Перетащите, чтобы изменить ширину столбцов"
                      onPointerDown={(event) => resizeColumn(event, c)} />
                  )}
                  {!readOnly && (
                    <span data-row-resize aria-hidden="true" title="Перетащите, чтобы изменить высоту строки"
                      onPointerDown={(event) => resizeRow(event, r)} />
                  )}
                  <div style={paragraphStyle(r)}>
                    {readOnly ? <span style={{ whiteSpace: 'pre-wrap' }}>{text}</span> : (
                      <AutoSizeTextarea
                        aria-label={`${path.length ? `Вложенная таблица, уровень ${path.length + 1}. ` : ''}Строка ${r + 1}, столбец ${c + 1}`}
                        value={text}
                        maxLength={10000}
                        style={CELL_INPUT_STYLE}
                        onFocus={() => onFocusCell(cellPath)}
                        onChange={(event) => onChangeTable(path, (target) => setCellText(target, r, c, event.target.value))}
                      />
                    )}
                  </div>
                  {contents?.images.map((image, index) => (
                    <span key={index} data-cell-image style={{ position: 'relative', display: 'block', marginTop: '2mm' }}>
                      <img
                        src={`data:${image.contentType};base64,${image.dataBase64}`}
                        alt={image.altText}
                        style={{ width: `${image.widthMm}mm`, maxWidth: '100%', height: 'auto', display: 'block', margin: '0 auto' }}
                      />
                      {!readOnly && (
                        <button type="button" data-cell-image-remove aria-label={`Удалить рисунок ${index + 1} из ячейки`}
                          title="Удалить рисунок" onClick={() => onChangeTable(path, (target) => removeCellImage(target, r, c, index))}>
                          ×
                        </button>
                      )}
                    </span>
                  ))}
                  {contents?.nestedTable && (
                    <TableView table={contents.nestedTable} path={cellPath} documentStyle={documentStyle} readOnly={readOnly}
                      active={active} onFocusCell={onFocusCell} onChangeTable={onChangeTable} />
                  )}
                </td>
              );
            })}
          </tr>
        ))}
      </tbody>
    </table>
  );
}

export function DocumentTableEditor({ block, documentStyle, readOnly, onChange, onRemove }: DocumentObjectEditorProps & { onRemove?: () => void }) {
  const table = block.source?.table;
  // Последняя ячейка с курсором: к её таблице относятся кнопки строк и столбцов.
  const [active, setActive] = useState<CellPath | null>(null);
  const [imageError, setImageError] = useState<string | null>(null);
  const imageInput = useRef<HTMLInputElement>(null);
  if (!table) return null;

  const apply = (next: DocumentTableData) => onChange({ ...block, source: { ...block.source!, table: next } });
  const changeTable = (path: CellPath, update: (target: DocumentTableData) => DocumentTableData | null) =>
    apply(updateTableAt(table, path, update));

  const activeCell = active && tableAt(table, active.slice(0, -1)) ? active : null;
  const targetPath: CellPath = activeCell ? activeCell.slice(0, -1) : [];
  const target = tableAt(table, targetPath) ?? table;
  const [cellRow, cellColumn] = activeCell ? activeCell[activeCell.length - 1] : [0, 0];
  const cellContents = activeCell ? target.cellContents?.[cellRow]?.[cellColumn] : undefined;
  const totalCells = cellCount(table);
  const canNest = Boolean(activeCell) && activeCell!.length < MAX_TABLE_DEPTH && !cellContents?.nestedTable
    && totalCells + 4 <= MAX_TABLE_CELLS;
  const canAddImage = Boolean(activeCell) && (cellContents?.images.length ?? 0) < MAX_CELL_IMAGES;

  const insertImage = async (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    event.target.value = '';
    if (!file || !activeCell) return;
    if (!['image/png', 'image/jpeg'].includes(file.type) || file.size > 2097152) {
      setImageError('Выберите PNG или JPEG размером не более 2 МБ.');
      return;
    }
    try {
      const image = (await readImageBlock(file)).image!;
      const width = Math.min(CELL_IMAGE_WIDTH_MM, image.widthMm);
      const sized = { ...image, widthMm: width, heightMm: Math.max(1, (image.heightMm * width) / image.widthMm) };
      setImageError(null);
      changeTable(targetPath, (current) => addCellImage(current, cellRow, cellColumn, sized));
    } catch {
      setImageError('Не удалось прочитать изображение.');
    }
  };

  return (
    <>
      <TableView table={table} path={[]} documentStyle={documentStyle} readOnly={readOnly} active={activeCell}
        onFocusCell={setActive} onChangeTable={changeTable} />
      {!readOnly && (
        <div data-editor-ui>
          <span data-editor-ui-label>{targetPath.length ? `Вложенная таблица (уровень ${targetPath.length + 1})` : 'Таблица'}</span>
          <button type="button" disabled={target.rows.length >= 100 || totalCells + target.rows[0].length > MAX_TABLE_CELLS}
            onClick={() => changeTable(targetPath, addRow)}>+ Строка</button>
          <button type="button" disabled={target.rows[0].length >= 20 || totalCells + target.rows.length > MAX_TABLE_CELLS}
            onClick={() => changeTable(targetPath, addColumn)}>+ Столбец</button>
          <button type="button" disabled={target.rows.length <= 1}
            onClick={() => changeTable(targetPath, removeLastRow)}>Убрать строку</button>
          <button type="button" disabled={target.rows[0].length <= 1}
            onClick={() => changeTable(targetPath, removeLastColumn)}>Убрать столбец</button>
          <label>
            <input type="checkbox" checked={target.headerRow}
              onChange={(event) => changeTable(targetPath, (current) => ({ ...current, headerRow: event.target.checked }))} />
            Строка заголовка
          </label>
          <span data-editor-ui-break />
          <span data-editor-ui-label>{activeCell ? `Ячейка ${cellRow + 1}×${cellColumn + 1}` : 'Поставьте курсор в ячейку'}</span>
          <button type="button" disabled={!canNest}
            title={activeCell && activeCell.length >= MAX_TABLE_DEPTH ? `Вложенность — не больше ${MAX_TABLE_DEPTH} уровней` : undefined}
            onClick={() => activeCell && changeTable(activeCell, () => newTable(2, 2, false))}>Таблица в ячейку</button>
          <button type="button" disabled={!canAddImage} onClick={() => imageInput.current?.click()}>Рисунок в ячейку</button>
          <input ref={imageInput} type="file" accept="image/png,image/jpeg" hidden onChange={(event) => void insertImage(event)} />
          {targetPath.length > 0 && (
            <button type="button" onClick={() => { changeTable(targetPath, () => null); setActive(null); }}>
              Удалить вложенную таблицу
            </button>
          )}
          {imageError && <span role="alert" data-editor-ui-error>{imageError}</span>}
          {onRemove && (
            <>
              <span data-editor-ui-break />
              <button type="button" onClick={onRemove}>Удалить таблицу</button>
            </>
          )}
        </div>
      )}
    </>
  );
}
