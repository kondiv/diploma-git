// Выбирает отображение таблиц, изображений и других объектов документа.
import { DocumentTableEditor } from './DocumentTableEditor';
import { DocumentImageEditor } from './DocumentImageEditor';
import { DocumentObjectCaption } from './DocumentObjectCaption';
import { DocumentContents } from './DocumentContents';
import { ImportedDocumentContents } from './ImportedDocumentContents';
import { ImportedImageCaption } from './ImportedImageCaption';
import type { DocumentObjectProps } from './DocumentObjectEditorProps';

export const OBJECT_TYPES = new Set(['table', 'image', 'footnote', 'table-of-contents', 'page-break']);

export function DocumentObject({
  block,
  blocks,
  numbers,
  readOnly,
  onChange,
  onRemove,
  onFocus,
  css,
  toc,
  documentStyle,
}: DocumentObjectProps) {
  const hasTable = Boolean(block.source?.table);
  const hasImage = Boolean(block.source?.image);
  const captionFormat = documentStyle.captions?.[hasTable ? 'table' : 'image'];
  const captionAbove = captionFormat?.position === 'Above' || (!captionFormat && hasTable);
  const footnoteNumber =
    blocks.filter((item) => item.type === 'footnote').findIndex((item) => item.id === block.id) + 1;
  const objectProps = { block, documentStyle, readOnly, onChange };
  const caption = <DocumentObjectCaption {...objectProps} blocks={blocks} />;
  const importedCaption = block.source?.importedImageCaption;

  return (
    <section
      id={'block-' + block.id}
      data-document-object={block.type}
      data-keep-with-next={block.source?.keepWithNextBlock || undefined}
      style={{ ...css, position: 'relative', ...(block.source?.sourceId ? {} : { margin: 0 }) }}
      onFocus={onFocus}
    >
      {captionAbove && caption}
      {hasTable && <DocumentTableEditor {...objectProps} />}
      {importedCaption?.beforeImage && (
        <ImportedImageCaption caption={importedCaption} documentStyle={documentStyle} />
      )}
      {hasImage && <DocumentImageEditor {...objectProps} />}
      {importedCaption && !importedCaption.beforeImage && (
        <ImportedImageCaption caption={importedCaption} documentStyle={documentStyle} />
      )}
      {block.type === 'footnote' && (
        <div>
          <sup>{footnoteNumber}</sup>{' '}
          {readOnly ? (
            block.text
          ) : (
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
      {block.type === 'table-of-contents' &&
        (block.source?.importedContents ? (
          <ImportedDocumentContents
            entries={block.source.importedContents}
            blocks={blocks}
            documentStyle={documentStyle}
          />
        ) : (
          <DocumentContents blocks={blocks} numbers={numbers} settings={toc} />
        ))}
      {block.type === 'page-break' && (
        <hr aria-label="Разрыв страницы" style={{ borderTop: '1px dashed #888' }} />
      )}
      {!captionAbove && caption}
      {!readOnly && (
        <div data-editor-ui style={{ top: 'calc(100% + 72px)' }}>
          <button type="button" onClick={onRemove}>
            Удалить {block.type === 'footnote' ? 'сноску' : 'элемент'}
          </button>
        </div>
      )}
    </section>
  );
}
