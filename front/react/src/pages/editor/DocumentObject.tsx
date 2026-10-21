import type { CSSProperties } from 'react';
import type { DocumentBlock, DemoStyle } from '../../demo/types';
import { AutoSizeTextarea } from './AutoSizeTextarea';
import { elementCss } from '../../demo/styleCss';
import { objectCaptionNumber, objectCaptionSeparator } from '../../documents/objectCaptions';

export const OBJECT_TYPES = new Set(['table', 'image', 'footnote', 'table-of-contents', 'page-break']);

export function DocumentObject({ block, blocks, numbers, readOnly, onChange, onRemove, onFocus, css, toc, documentStyle }: {
  block: DocumentBlock; blocks: DocumentBlock[]; numbers: Map<string, string>; readOnly: boolean;
  onChange: (block: DocumentBlock) => void; onRemove: () => void; onFocus: () => void; css: CSSProperties;
  toc?: DemoStyle['tableOfContents'];
  documentStyle: DemoStyle;
}) {
  const table = block.source?.table;
  const image = block.source?.image;
  const format = documentStyle.captions?.[table ? 'table' : 'image'];
  const captionNumber = objectCaptionNumber(blocks, block.id, format?.numbering);
  const automaticPrefix = `${format?.label ?? (table ? 'Таблица' : 'Рисунок')} ${captionNumber}`;
  const hasCaption = Boolean(block.source?.caption || block.source?.captionPrefix);
  const caption = (table || image) && (hasCaption || !readOnly) ? <div data-editor-ui={hasCaption ? undefined : true} style={elementCss(documentStyle.elements[table ? 'table-caption' : 'figure-caption'])}>
    {readOnly ? <span>{block.source?.captionPrefix ?? automaticPrefix}</span> : <input
      aria-label={table ? 'Обозначение и номер таблицы' : 'Обозначение и номер рисунка'}
      title="Измените обозначение и номер. Очистите поле для автоматической нумерации."
      placeholder={automaticPrefix} maxLength={200} value={block.source?.captionPrefix ?? automaticPrefix}
      style={{ font: 'inherit', color: 'inherit', border: 0, borderBottom: '1px dotted #aaa', padding: 0, background: 'transparent', width: `${Math.max(10, (block.source?.captionPrefix ?? automaticPrefix).length + 1)}ch`, maxWidth: '100%' }}
      onChange={(event) => onChange({ ...block, source: { ...block.source!, captionPrefix: event.target.value.trim() ? event.target.value : null } })} />}
    <span>{objectCaptionSeparator(format?.separator)}</span>
    {readOnly ? block.source?.caption : <input aria-label={table ? 'Подпись таблицы' : 'Подпись рисунка'}
      placeholder="Добавить подпись" maxLength={1000} value={block.source?.caption ?? ''}
      style={{ font: 'inherit', color: 'inherit', border: 0, padding: 0, background: 'transparent', width: '70%' }}
      onChange={(event) => onChange({ ...block, source: { ...block.source!, caption: event.target.value || null } })} />}
    {hasCaption && format?.endPunctuation}
    {!readOnly && block.source?.captionPrefix && <div data-editor-ui><button type="button"
      onClick={() => onChange({ ...block, source: { ...block.source!, captionPrefix: null } })}>Автоматический номер</button></div>}
  </div> : null;
  const above = format?.position === 'Above' || !format && Boolean(table);
  const setRows = (rows: string[][]) => onChange({ ...block, source: { ...block.source!, table: { ...table!, rows } } });
  return <section id={`block-${block.id}`} data-document-object={block.type} style={{ ...css, position: 'relative', margin: 0 }} onFocus={onFocus}>
    {above && caption}
    {table && <>
      <table style={{ borderCollapse: 'collapse', width: `${documentStyle.table?.widthPercent ?? 100}%`, tableLayout: 'fixed' }}><tbody>{table.rows.map((row, r) =>
        <tr key={r}>{row.map((cell, c) => <td key={c} style={{ border: `${documentStyle.table?.borderWidthPt ?? 0.5}pt solid ${documentStyle.table?.borderColor ?? '#000'}`, padding: `${documentStyle.table?.cellPaddingMm ?? 2}mm`, verticalAlign: 'top',
          overflowWrap: 'anywhere' }}>
          <div style={{ ...elementCss((r === 0 && table.headerRow ? documentStyle.table?.header : documentStyle.table?.cell) ?? { ...documentStyle.elements.body, fontSize: 12, lineSpacing: 1 }), minWidth: 0 }}>
          {readOnly ? <span style={{ whiteSpace: 'pre-wrap' }}>{cell}</span> : <AutoSizeTextarea aria-label={`Строка ${r + 1}, столбец ${c + 1}`}
            value={cell} maxLength={10000} style={{ display: 'block', boxSizing: 'border-box', width: '100%', resize: 'none', font: 'inherit', lineHeight: 'inherit', textAlign: 'inherit', textIndent: 'inherit', color: 'inherit', background: 'transparent', overflowWrap: 'anywhere', padding: 0, border: 0, borderRadius: 0 }}
            onChange={(event) => setRows(table.rows.map((previous, ri) => ri === r ? previous.map((value, ci) => ci === c ? event.target.value : value) : previous))} />}
          </div>
        </td>)}</tr>)}</tbody></table>
      {!readOnly && <div data-editor-ui>
        <button type="button" disabled={table.rows.length >= 100} onClick={() => setRows([...table.rows, table.rows[0].map(() => '')])}>+ Строка</button>{' '}
        <button type="button" disabled={table.rows[0].length >= 20} onClick={() => setRows(table.rows.map((row) => [...row, '']))}>+ Столбец</button>{' '}
        <button type="button" disabled={table.rows.length <= 1} onClick={() => setRows(table.rows.slice(0, -1))}>Убрать последнюю строку</button>{' '}
        <button type="button" disabled={table.rows[0].length <= 1} onClick={() => setRows(table.rows.map((row) => row.slice(0, -1)))}>Убрать последний столбец</button>{' '}
        <label><input type="checkbox" checked={table.headerRow} onChange={(event) => onChange({ ...block, source: { ...block.source!, table: { ...table, headerRow: event.target.checked } } })} /> Строка заголовка</label>
      </div>}
    </>}
    {image && <figure style={{ margin: 0 }}>
      <img src={`data:${image.contentType};base64,${image.dataBase64}`} alt={image.altText} style={{ width: `${image.widthMm}mm`, maxWidth: '100%', height: 'auto', display: 'block', margin: '0 auto' }} />
      {!readOnly && <figcaption data-editor-ui>
        <label>Описание <input value={image.altText} maxLength={1000} onChange={(event) => onChange({ ...block, source: { ...block.source!, image: { ...image, altText: event.target.value } } })} /></label>{' '}
        <label>Ширина, мм <input type="number" min={1} max={500} value={image.widthMm} onChange={(event) => {
          const width = Math.max(1, Math.min(500, Number(event.target.value)));
          onChange({ ...block, source: { ...block.source!, image: { ...image, widthMm: width, heightMm: Math.max(1, Math.min(500, image.heightMm * width / image.widthMm)) } } });
        }} /></label>
      </figcaption>}
    </figure>}
    {block.type === 'footnote' && <div>
      <sup>{blocks.filter((item) => item.type === 'footnote').findIndex((item) => item.id === block.id) + 1}</sup>{' '}
      {readOnly ? block.text : <label>Текст сноски <textarea aria-label="Текст сноски" value={block.text} maxLength={10000} onChange={(event) => onChange({ ...block, text: event.target.value })} /></label>}
      <small> В DOCX текст будет внизу страницы, знак сноски — в этой позиции.</small>
    </div>}
    {block.type === 'table-of-contents' && <nav aria-label="Автоматическое оглавление">
      {blocks.filter((item) => item.type === 'structural-heading' ? (toc?.includeStructuralHeadings ?? true) && !['СОДЕРЖАНИЕ', 'ОГЛАВЛЕНИЕ'].includes(item.text.trim().toLocaleUpperCase('ru')) : item.type.startsWith('heading-')
        && Number(item.type.slice(-1)) >= (toc?.minimumHeadingLevel ?? 1) && Number(item.type.slice(-1)) <= (toc?.maximumHeadingLevel ?? 4))
        .map((heading) => <div key={heading.id} style={{ paddingLeft: heading.type === 'structural-heading' ? 0 : (Number(heading.type.slice(-1)) - 1) * 12 }}>
        <a href={`#block-${heading.id}`}>{numbers.get(heading.id)} {heading.text}</a>
      </div>)}
    </nav>}
    {block.type === 'page-break' && <hr aria-label="Разрыв страницы" style={{ borderTop: '1px dashed #888' }} />}
    {!above && caption}
    {!readOnly && <div data-editor-ui style={{ top: 'calc(100% + 72px)' }}><button type="button" onClick={onRemove}>Удалить {block.type === 'footnote' ? 'сноску' : 'элемент'}</button></div>}
  </section>;
}
