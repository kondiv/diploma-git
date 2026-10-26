// Отображает таблицу документа и обрабатывает изменение её ячеек.
import type { CSSProperties } from 'react';
import { elementCss } from '../../demo/styleCss';
import { formatFromServer } from '../../documents/styleMapping';
import { AutoSizeTextarea } from './AutoSizeTextarea';
import type { DocumentObjectEditorProps } from './DocumentObjectEditorProps';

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

export function DocumentTableEditor({ block, documentStyle, readOnly, onChange }: DocumentObjectEditorProps) {
  const table = block.source?.table;
  if (!table) return null;

  const setRows = (rows: string[][]) =>
    onChange({
      ...block,
      source: { ...block.source!, table: { ...table, rows } },
    });

  const changeCell = (rowIndex: number, columnIndex: number, text: string) => {
    setRows(
      table.rows.map((row, currentRow) =>
        currentRow === rowIndex
          ? row.map((value, currentColumn) => (currentColumn === columnIndex ? text : value))
          : row,
      ),
    );
  };

  const cellStyle: CSSProperties = {
    border: `${documentStyle.table?.borderWidthPt ?? 0.5}pt solid ${documentStyle.table?.borderColor ?? '#000'}`,
    padding: `${documentStyle.table?.cellPaddingMm ?? 2}mm`,
    verticalAlign: 'top',
    overflowWrap: 'anywhere',
  };

  const getParagraphStyle = (rowIndex: number, columnIndex: number) => {
    const imported = table.cellFormatting?.[rowIndex]?.[columnIndex];
    if (imported) return elementCss(formatFromServer(imported, documentStyle.elements.body));
    const isHeader = rowIndex === 0 && table.headerRow;
    const format = isHeader ? documentStyle.table?.header : documentStyle.table?.cell;
    const fallback = { ...documentStyle.elements.body, fontSize: 12, lineSpacing: 1 };
    return { ...elementCss(format ?? fallback), minWidth: 0 };
  };

  return (
    <>
      <table
        style={{
          borderCollapse: 'collapse',
          width: `${documentStyle.table?.widthPercent ?? 100}%`,
          tableLayout: 'fixed',
        }}
      >
        <tbody>
          {table.rows.map((row, rowIndex) => (
            <tr key={rowIndex}>
              {row.map((cell, columnIndex) => (
                <td key={columnIndex} style={cellStyle}>
                  <div style={getParagraphStyle(rowIndex, columnIndex)}>
                    {readOnly ? (
                      <span style={{ whiteSpace: 'pre-wrap' }}>{cell}</span>
                    ) : (
                      <AutoSizeTextarea
                        aria-label={`Строка ${rowIndex + 1}, столбец ${columnIndex + 1}`}
                        value={cell}
                        maxLength={10000}
                        style={{ ...CELL_INPUT_STYLE }}
                        onChange={(event) => changeCell(rowIndex, columnIndex, event.target.value)}
                      />
                    )}
                  </div>
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
      {!readOnly && !block.source?.sourceId && (
        <div data-editor-ui>
          <button
            type="button"
            disabled={table.rows.length >= 100}
            onClick={() => setRows([...table.rows, table.rows[0].map(() => '')])}
          >
            + Строка
          </button>{' '}
          <button
            type="button"
            disabled={table.rows[0].length >= 20}
            onClick={() => setRows(table.rows.map((row) => [...row, '']))}
          >
            + Столбец
          </button>{' '}
          <button
            type="button"
            disabled={table.rows.length <= 1}
            onClick={() => setRows(table.rows.slice(0, -1))}
          >
            Убрать последнюю строку
          </button>{' '}
          <button
            type="button"
            disabled={table.rows[0].length <= 1}
            onClick={() => setRows(table.rows.map((row) => row.slice(0, -1)))}
          >
            Убрать последний столбец
          </button>{' '}
          <label>
            <input
              type="checkbox"
              checked={table.headerRow}
              onChange={(event) =>
                onChange({
                  ...block,
                  source: { ...block.source!, table: { ...table, headerRow: event.target.checked } },
                })
              }
            />{' '}
            Строка заголовка
          </label>
        </div>
      )}
    </>
  );
}
