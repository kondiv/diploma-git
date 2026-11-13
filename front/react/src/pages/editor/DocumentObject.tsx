import { DocumentTableEditor } from './DocumentTableEditor';
import { DocumentImageEditor } from './DocumentImageEditor';
import { DocumentObjectCaption } from './DocumentObjectCaption';
import { DocumentContents } from './DocumentContents';
import type { DocumentObjectProps } from './DocumentObjectEditorProps';

export const OBJECT_TYPES = new Set(['table', 'image', 'footnote', 'table-of-contents', 'page-break']);

export function DocumentObject({
  block, blocks, numbers, readOnly, onChange, onRemove, onFocus, css, toc, documentStyle,
}: DocumentObjectProps) {
  const hasTable = Boolean(block.source?.table);
  const hasImage = Boolean(block.source?.image);
  const captionFormat = documentStyle.captions?.[hasTable ? 'table' : 'image'];
  const captionAbove = captionFormat?.position === 'Above' || !captionFormat && hasTable;
  const footnoteNumber = blocks.filter((item) => item.type === 'footnote')
    .findIndex((item) => item.id === block.id) + 1;
  const objectProps = { block, documentStyle, readOnly, onChange };
  const caption = <DocumentObjectCaption {...objectProps} blocks={blocks} />;

  return (
    <section
      id={'block-' + block.id}
      data-document-object={block.type}
      data-page-size={block.source?.pageSetup?.size}
      data-page-orientation={block.source?.pageSetup?.orientation}
      style={{ ...css, position: 'relative', margin: 0 }}
      onFocus={onFocus}
    >
      {captionAbove && caption}
      {hasTable && <DocumentTableEditor {...objectProps} onRemove={onRemove} />}
      {hasImage && <DocumentImageEditor {...objectProps} />}
      {block.type === 'footnote' && (
        <div>
          <sup>{footnoteNumber}</sup>{' '}
          {readOnly ? block.text : (
            <label>
              Текст сноски
              <textarea
                aria-label="Текст сноски"
                value={block.text}
                maxLength={10000}
                onChange={(event) => onChange({ ...block, text: event.target.value })}
              />
            </label>
          )}
          <small> В DOCX текст будет внизу страницы, знак сноски — в этой позиции.</small>
        </div>
      )}
      {block.type === 'table-of-contents' && <DocumentContents blocks={blocks} numbers={numbers} settings={toc} documentStyle={documentStyle} />}
      {block.type === 'page-break' && <hr aria-label="Разрыв страницы" style={{ borderTop: '1px dashed #888' }} />}
      {!captionAbove && caption}
      {/* У таблицы удаление — в её собственной панели: та выше и перекрыла бы отдельное окошко. */}
      {!readOnly && !hasTable && (
        <div data-editor-ui style={{ top: 'calc(100% + 72px)' }}>
          <button type="button" onClick={onRemove}>Удалить {block.type === 'footnote' ? 'сноску' : 'элемент'}</button>
        </div>
      )}
    </section>
  );
}
