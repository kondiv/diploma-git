import {
  useCallback,
  useLayoutEffect,
  useRef,
  type ClipboardEvent,
  type CSSProperties,
  type KeyboardEvent,
  type RefObject,
} from 'react';
import { elementCss } from '../../demo/styleCss';
import type { BlockType, DemoStyle, DocumentBlock } from '../../demo/types';
import { getCaretOffset, hasSelection, setCaretOffset } from './caret';
import styles from './BlockEditor.module.css';

const PLACEHOLDERS: Record<BlockType, string> = {
  'heading-1': 'Заголовок раздела',
  'heading-2': 'Заголовок подраздела',
  'heading-3': 'Заголовок пункта',
  body: 'Начните писать…',
  'numbered-list': 'Пункт перечисления',
  'unordered-list': 'Пункт перечисления',
  'bibliography-item': 'Источник: автор, название, год',
  'figure-caption': 'Название рисунка',
};

/** Блоки, после которых Enter продолжает тот же тип. */
const CONTINUES_TYPE = new Set<BlockType>(['numbered-list', 'unordered-list', 'bibliography-item']);

export interface BlockEditorController {
  focusBlock: (id: string, offset?: number) => void;
}

interface BlockEditorProps {
  blocks: DocumentBlock[];
  onChange: (blocks: DocumentBlock[]) => void;
  style: DemoStyle;
  numbers: Map<string, string>;
  activeBlockId: string | null;
  onActiveChange: (id: string) => void;
  /** Блоки с открытыми комментариями. */
  commentedIds: Set<string>;
  /** Блок выбранного комментария — подсвечивается. */
  highlightedId: string | null;
  controllerRef: RefObject<BlockEditorController | null>;
  /** Только чтение: нет прав на изменение или изменение запрещено интерфейсом. */
  readOnly?: boolean;
}

const newId = () => crypto.randomUUID();

export function BlockEditor({
  blocks,
  onChange,
  style,
  numbers,
  activeBlockId,
  onActiveChange,
  commentedIds,
  highlightedId,
  controllerRef,
  readOnly = false,
}: BlockEditorProps) {
  const elements = useRef(new Map<string, HTMLElement>());
  const pendingFocus = useRef<{ id: string; offset: number } | null>(null);

  const focusBlock = useCallback((id: string, offset = Number.MAX_SAFE_INTEGER) => {
    const element = elements.current.get(id);
    if (element) {
      setCaretOffset(element, offset);
      element.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
    } else {
      pendingFocus.current = { id, offset };
    }
  }, []);

  useLayoutEffect(() => {
    controllerRef.current = { focusBlock };
  }, [controllerRef, focusBlock]);

  // Фокус на блок, который только что появился после Enter/слияния.
  useLayoutEffect(() => {
    const pending = pendingFocus.current;
    if (!pending) return;
    const element = elements.current.get(pending.id);
    if (element) {
      pendingFocus.current = null;
      setCaretOffset(element, pending.offset);
    }
  });

  const requestFocus = (id: string, offset: number) => {
    pendingFocus.current = { id, offset };
  };

  const handleKeyDown = (event: KeyboardEvent<HTMLElement>, index: number) => {
    const block = blocks[index];
    const element = event.currentTarget;
    const text = element.textContent ?? '';
    const offset = getCaretOffset(element) ?? text.length;

    if (event.key === 'Enter') {
      event.preventDefault();
      if (event.shiftKey) return;

      // Пустой пункт списка завершает перечисление.
      if (CONTINUES_TYPE.has(block.type) && !text.trim()) {
        onChange(blocks.map((item) => (item.id === block.id ? { ...item, type: 'body' } : item)));
        requestFocus(block.id, 0);
        return;
      }

      const next: DocumentBlock = {
        id: newId(),
        type: CONTINUES_TYPE.has(block.type) ? block.type : 'body',
        text: text.slice(offset),
      };
      const updated = [...blocks];
      updated[index] = { ...block, text: text.slice(0, offset) };
      updated.splice(index + 1, 0, next);
      onChange(updated);
      requestFocus(next.id, 0);
      return;
    }

    if (event.key === 'Backspace' && offset === 0 && !hasSelection()) {
      if (block.type !== 'body') {
        // Сначала снимаем семантику блока, как в привычных редакторах.
        event.preventDefault();
        onChange(blocks.map((item) => (item.id === block.id ? { ...item, type: 'body' } : item)));
        requestFocus(block.id, 0);
        return;
      }
      if (index > 0) {
        event.preventDefault();
        const previous = blocks[index - 1];
        const updated = blocks.filter((item) => item.id !== block.id);
        updated[index - 1] = { ...previous, text: previous.text + text };
        onChange(updated);
        requestFocus(previous.id, previous.text.length);
      }
      return;
    }

    if (event.key === 'Delete' && offset === text.length && !hasSelection() && index < blocks.length - 1) {
      event.preventDefault();
      const next = blocks[index + 1];
      const updated = blocks.filter((item) => item.id !== next.id);
      updated[index] = { ...block, text: text + next.text };
      onChange(updated);
      requestFocus(block.id, text.length);
      return;
    }

    if (event.key === 'ArrowUp' && offset === 0 && index > 0) {
      event.preventDefault();
      focusBlock(blocks[index - 1].id);
      return;
    }

    if (event.key === 'ArrowDown' && offset === text.length && index < blocks.length - 1) {
      event.preventDefault();
      focusBlock(blocks[index + 1].id, 0);
    }
  };

  const handleInput = (id: string, element: HTMLElement) => {
    const text = element.textContent ?? '';
    // Браузеры оставляют <br> в опустевшем блоке — убираем, чтобы работал плейсхолдер.
    if (!text && element.innerHTML) element.innerHTML = '';
    onChange(blocks.map((item) => (item.id === id ? { ...item, text } : item)));
  };

  // Только простой текст: оформление задаёт стиль, а не вставленная разметка.
  const handlePaste = (event: ClipboardEvent<HTMLElement>) => {
    event.preventDefault();
    const text = event.clipboardData.getData('text/plain').replace(/\s*\n\s*/g, ' ');
    document.execCommand('insertText', false, text);
  };

  return (
    <div className={styles.editor}>
      {blocks.map((block, index) => (
        <EditableBlock
          key={block.id}
          block={block}
          number={numbers.get(block.id)}
          css={elementCss(style.elements[block.type])}
          isActive={block.id === activeBlockId}
          hasComment={commentedIds.has(block.id)}
          isHighlighted={block.id === highlightedId}
          readOnly={readOnly}
          register={(element) => {
            if (element) elements.current.set(block.id, element);
            else elements.current.delete(block.id);
          }}
          onFocus={() => onActiveChange(block.id)}
          onInput={(element) => handleInput(block.id, element)}
          onKeyDown={(event) => handleKeyDown(event, index)}
          onPaste={handlePaste}
        />
      ))}
    </div>
  );
}

interface EditableBlockProps {
  block: DocumentBlock;
  number: string | undefined;
  css: CSSProperties;
  isActive: boolean;
  hasComment: boolean;
  isHighlighted: boolean;
  readOnly: boolean;
  register: (element: HTMLElement | null) => void;
  onFocus: () => void;
  onInput: (element: HTMLElement) => void;
  onKeyDown: (event: KeyboardEvent<HTMLElement>) => void;
  onPaste: (event: ClipboardEvent<HTMLElement>) => void;
}

function EditableBlock({
  block,
  number,
  css,
  isActive,
  hasComment,
  isHighlighted,
  readOnly,
  register,
  onFocus,
  onInput,
  onKeyDown,
  onPaste,
}: EditableBlockProps) {
  const ref = useRef<HTMLDivElement>(null);

  // Содержимое неуправляемое: DOM обновляем только при программном изменении текста,
  // иначе React сбрасывал бы каретку при каждом нажатии.
  useLayoutEffect(() => {
    const element = ref.current;
    if (element && element.textContent !== block.text) element.textContent = block.text;
  }, [block.text]);

  const className = [
    styles.block,
    styles[block.type],
    isActive ? styles.active : null,
    hasComment ? styles.commented : null,
    isHighlighted ? styles.highlighted : null,
  ]
    .filter(Boolean)
    .join(' ');

  return (
    <>
      {block.type === 'figure-caption' && (
        <div className={styles.figure} aria-hidden="true">
          Изображение появится после загрузки файлов через API
        </div>
      )}
      <div
        ref={(element) => {
          ref.current = element;
          register(element);
        }}
        className={className}
        style={css}
        contentEditable={!readOnly}
        suppressContentEditableWarning
        role="textbox"
        aria-multiline="false"
        aria-readonly={readOnly || undefined}
        tabIndex={readOnly ? 0 : undefined}
        aria-label={PLACEHOLDERS[block.type]}
        data-number={number}
        data-placeholder={PLACEHOLDERS[block.type]}
        spellCheck
        onFocus={onFocus}
        onInput={(event) => onInput(event.currentTarget)}
        onKeyDown={onKeyDown}
        onPaste={onPaste}
      />
    </>
  );
}
