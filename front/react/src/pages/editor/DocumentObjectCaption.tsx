// Позволяет редактировать подпись объекта и сохраняет её выравнивание.
import { elementCss } from '../../demo/styleCss';
import type { DocumentBlock } from '../../demo/types';
import { objectCaptionNumber, objectCaptionSeparator } from '../../documents/objectCaptions';
import type { DocumentObjectEditorProps } from './DocumentObjectEditorProps';

interface DocumentObjectCaptionProps extends DocumentObjectEditorProps {
  blocks: DocumentBlock[];
}

const INPUT_STYLE = { font: 'inherit', color: 'inherit', border: 0, padding: 0, background: 'transparent' };

export function DocumentObjectCaption({
  block,
  blocks,
  documentStyle,
  readOnly,
  onChange,
}: DocumentObjectCaptionProps) {
  if (block.source?.sourceId && !block.source.caption && !block.source.captionPrefix) return null;
  const isTable = Boolean(block.source?.table);
  const hasCaption = Boolean(block.source?.caption || block.source?.captionPrefix);
  if ((!block.source?.table && !block.source?.image) || (readOnly && !hasCaption)) return null;

  const format = documentStyle.captions?.[isTable ? 'table' : 'image'];
  const number = objectCaptionNumber(blocks, block.id, format?.numbering);
  const automaticPrefix = `${format?.label ?? (isTable ? 'Таблица' : 'Рисунок')} ${number}`;
  const prefix = block.source?.captionPrefix ?? automaticPrefix;
  const prefixLabel = isTable ? 'Обозначение и номер таблицы' : 'Обозначение и номер рисунка';
  const captionLabel = isTable ? 'Подпись таблицы' : 'Подпись рисунка';

  const updateCaption = (changes: { caption?: string | null; captionPrefix?: string | null }) =>
    onChange({
      ...block,
      source: { ...block.source!, ...changes },
    });

  return (
    <div
      data-editor-ui={hasCaption ? undefined : true}
      style={elementCss(documentStyle.elements[isTable ? 'table-caption' : 'figure-caption'])}
    >
      {readOnly ? (
        <span>{prefix}</span>
      ) : (
        <input
          aria-label={prefixLabel}
          title="Измените обозначение и номер. Очистите поле для автоматической нумерации."
          placeholder={automaticPrefix}
          maxLength={200}
          value={prefix}
          style={{
            ...INPUT_STYLE,
            borderBottom: '1px dotted #aaa',
            fieldSizing: 'content',
            minWidth: '1ch',
            maxWidth: '100%',
            textAlign: 'inherit',
          }}
          onChange={(event) =>
            updateCaption({ captionPrefix: event.target.value.trim() ? event.target.value : null })
          }
        />
      )}
      <span>{objectCaptionSeparator(format?.separator)}</span>
      {readOnly ? (
        block.source?.caption
      ) : (
        <input
          aria-label={captionLabel}
          placeholder="Добавить подпись"
          maxLength={1000}
          value={block.source?.caption ?? ''}
          style={{
            ...INPUT_STYLE,
            fieldSizing: 'content',
            minWidth: '1ch',
            maxWidth: '100%',
            textAlign: 'inherit',
          }}
          onChange={(event) => updateCaption({ caption: event.target.value || null })}
        />
      )}
      {hasCaption && format?.endPunctuation}
      {!readOnly && block.source?.captionPrefix && (
        <div data-editor-ui>
          <button type="button" onClick={() => updateCaption({ captionPrefix: null })}>
            Автоматический номер
          </button>
        </div>
      )}
    </div>
  );
}
