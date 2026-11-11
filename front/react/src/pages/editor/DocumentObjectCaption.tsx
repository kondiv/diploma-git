import type { CSSProperties, InputHTMLAttributes } from 'react';
import { elementCss } from '../../demo/styleCss';
import type { DocumentBlock } from '../../demo/types';
import { objectCaptionNumber, objectCaptionSeparator } from '../../documents/objectCaptions';
import type { DocumentObjectEditorProps } from './DocumentObjectEditorProps';

interface DocumentObjectCaptionProps extends DocumentObjectEditorProps {
  blocks: DocumentBlock[];
}

const INPUT_STYLE: CSSProperties = {
  gridArea: '1 / 1',
  width: '100%',
  minWidth: 0,
  font: 'inherit',
  color: 'inherit',
  textAlign: 'inherit',
  border: 0,
  padding: 0,
  background: 'transparent',
};

/**
 * Поле шириной в свой текст: невидимая копия задаёт ширину. Иначе широкое поле с текстом у левого края
 * сбивало бы выравнивание подписи из стиля (рисунок — по центру, таблица — по левому краю).
 */
function FittedInput({ value, placeholder, style, ...props }: InputHTMLAttributes<HTMLInputElement> & { value: string }) {
  return (
    <span style={{ display: 'inline-grid', maxWidth: '100%', verticalAlign: 'top' }}>
      <span aria-hidden="true" style={{ gridArea: '1 / 1', visibility: 'hidden', whiteSpace: 'pre', overflow: 'hidden' }}>
        {(value || placeholder || '') + ' '}
      </span>
      {/* size={1}: иначе встроенная ширина поля (~20 знаков) раздвигает подпись. */}
      <input {...props} size={1} value={value} placeholder={placeholder} style={{ ...INPUT_STYLE, ...style }} />
    </span>
  );
}

export function DocumentObjectCaption({ block, blocks, documentStyle, readOnly, onChange }: DocumentObjectCaptionProps) {
  const isTable = Boolean(block.source?.table);
  const hasCaption = Boolean(block.source?.caption || block.source?.captionPrefix);
  if (!block.source?.table && !block.source?.image || readOnly && !hasCaption) return null;

  const format = documentStyle.captions?.[isTable ? 'table' : 'image'];
  const number = objectCaptionNumber(blocks, block.id, format?.numbering);
  const automaticPrefix = `${format?.label ?? (isTable ? 'Таблица' : 'Рисунок')} ${number}`;
  const prefix = block.source?.captionPrefix ?? automaticPrefix;
  const prefixLabel = isTable ? 'Обозначение и номер таблицы' : 'Обозначение и номер рисунка';
  const captionLabel = isTable ? 'Подпись таблицы' : 'Подпись рисунка';

  const updateCaption = (changes: { caption?: string | null; captionPrefix?: string | null }) => onChange({
    ...block, source: { ...block.source!, ...changes },
  });

  return (
    <div data-editor-ui={hasCaption ? undefined : true}
      style={elementCss(documentStyle.elements[isTable ? 'table-caption' : 'figure-caption'])}>
      {readOnly ? <span>{prefix}</span> : (
        <FittedInput
          aria-label={prefixLabel}
          title="Измените обозначение и номер. Очистите поле для автоматической нумерации."
          placeholder={automaticPrefix}
          maxLength={200}
          value={prefix}
          style={{ borderBottom: '1px dotted #aaa' }}
          onChange={(event) => updateCaption({ captionPrefix: event.target.value.trim() ? event.target.value : null })}
        />
      )}
      <span>{objectCaptionSeparator(format?.separator)}</span>
      {readOnly ? block.source?.caption : (
        <FittedInput
          aria-label={captionLabel}
          placeholder="Добавить подпись"
          maxLength={1000}
          value={block.source?.caption ?? ''}
          onChange={(event) => updateCaption({ caption: event.target.value || null })}
        />
      )}
      {hasCaption && format?.endPunctuation}
      {!readOnly && block.source?.captionPrefix && (
        <div data-editor-ui>
          <button type="button" onClick={() => updateCaption({ captionPrefix: null })}>Автоматический номер</button>
        </div>
      )}
    </div>
  );
}
