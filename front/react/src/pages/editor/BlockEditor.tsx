// Отображает и редактирует текстовый блок документа с его форматированием.
import {
  Fragment,
  useCallback,
  useLayoutEffect,
  useRef,
  useState,
  type ClipboardEvent,
  type CSSProperties,
  type KeyboardEvent,
  type RefObject,
} from 'react';
import { elementCss } from '../../demo/styleCss';
import { formatFromServer } from '../../documents/styleMapping';
import type { BlockType, DemoStyle, DocumentBlock } from '../../demo/types';
import { mergeBlockSources, sliceBlockSource, toServerContent } from '../../documents/serverModel';
import { inlineNodes, readInlineRuns } from './inlineFormatting';
import { getCaretOffset, hasSelection, scrollCaretIntoView, setCaretOffset } from './caret';
import styles from './BlockEditor.module.css';
import { DocumentObject, OBJECT_TYPES } from './DocumentObject';
import {
  addBibliographySource,
  bibliographySources,
  insertSourceCitation,
  synchronizeBibliography,
} from '../../documents/bibliography';
import { SourcePicker, type SourcePickerTarget } from './SourcePicker';
import { changeBlockType } from '../../documents/changeBlockType';

const PLACEHOLDERS: Record<BlockType, string> = {
  'structural-heading': 'ВВЕДЕНИЕ',
  'heading-4': 'Заголовок подпункта',
  'heading-5': 'Заголовок 5',
  'heading-6': 'Заголовок 6',
  'heading-7': 'Заголовок 7',
  'heading-8': 'Заголовок 8',
  'heading-9': 'Заголовок 9',
  table: '',
  image: '',
  footnote: 'Текст сноски',
  'table-of-contents': '',
  'page-break': '',
  'lettered-list': 'Пункт перечисления',
  'table-caption': 'Название таблицы',
  note: 'Примечание',
  'appendix-label': 'ПРИЛОЖЕНИЕ А',
  'appendix-title': 'Название приложения',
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
const CONTINUES_TYPE = new Set<BlockType>([
  'numbered-list',
  'unordered-list',
  'lettered-list',
  'bibliography-item',
]);

export interface BlockEditorController {
  focusBlock: (id: string, offset?: number) => void;
  toggleBold?: () => void;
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
  onChange: commitChange,
  style,
  numbers,
  activeBlockId,
  onActiveChange,
  commentedIds,
  highlightedId,
  controllerRef,
  readOnly = false,
}: BlockEditorProps) {
  const [citation, setCitation] = useState<SourcePickerTarget | null>(null);
  const onChange = useCallback(
    (next: DocumentBlock[]) => commitChange(synchronizeBibliography(next)),
    [commitChange],
  );
  const elements = useRef(new Map<string, HTMLElement>());
  const editorRef = useRef<HTMLDivElement>(null);
  const pendingFocus = useRef<{ id: string; offset: number; focused?: boolean } | null>(null);

  const focusBlock = useCallback((id: string, offset = Number.MAX_SAFE_INTEGER) => {
    const element = elements.current.get(id);
    if (element) {
      setCaretOffset(element, offset);
      scrollCaretIntoView(element);
    } else {
      pendingFocus.current = { id, offset };
    }
  }, []);

  // Выбор другого типа блока меняет высоту панели инструментов. Уточняем видимость
  // каретки после обновления DOM, когда доступная высота области ввода уже окончательная.
  useLayoutEffect(() => {
    const element = activeBlockId ? elements.current.get(activeBlockId) : undefined;
    if (element && document.activeElement === element && element.hasAttribute('data-server-layout-block')) {
      scrollCaretIntoView(element);
    }
  }, [activeBlockId]);

  useLayoutEffect(() => {
    controllerRef.current = {
      focusBlock,
      toggleBold: () => {
        if (readOnly) return;
        const selection = window.getSelection();
        if (!selection?.rangeCount) return;
        const range = selection.getRangeAt(0);
        const contains = (node: Node) =>
          [...elements.current.values()].some((element) => element.contains(node));
        if (!contains(range.startContainer) || !contains(range.endContainer)) return;
        document.execCommand('bold');
        onChange(
          blocks.map((block) => {
            const element = elements.current.get(block.id);
            if (!element) return block;
            const text = element.textContent ?? '';
            const runs = readInlineRuns(element);
            const source = { ...toServerContent([block]).blocks[0], text, runs };
            return { ...block, text, source };
          }),
        );
      },
    };
  }, [blocks, controllerRef, focusBlock, onChange, readOnly]);

  // Новому блоку сначала ставим каретку без прокрутки. Прокручиваем после серверного размещения.
  const completePendingFocus = useCallback(() => {
    const pending = pendingFocus.current;
    if (!pending) return;
    const element = elements.current.get(pending.id);
    if (element) {
      const awaitingLayout = element.closest('[data-server-pages]')
        && !element.hasAttribute('data-server-layout-block');
      if (awaitingLayout) {
        if (!pending.focused && element.hasAttribute('data-server-pending-block')) {
          setCaretOffset(element, pending.offset);
          pending.focused = true;
        }
        return;
      }
      const offset = pending.focused ? getCaretOffset(element) ?? pending.offset : pending.offset;
      pendingFocus.current = null;
      setCaretOffset(element, offset);
      scrollCaretIntoView(element);
    }
  }, []);

  useLayoutEffect(completePendingFocus);

  useLayoutEffect(() => {
    const flow = editorRef.current?.closest('[data-server-pages]');
    flow?.addEventListener('server-document-layout', completePendingFocus);
    flow?.addEventListener('server-document-pending-layout', completePendingFocus);
    return () => {
      flow?.removeEventListener('server-document-layout', completePendingFocus);
      flow?.removeEventListener('server-document-pending-layout', completePendingFocus);
    };
  }, [completePendingFocus]);

  const requestFocus = (id: string, offset: number) => {
    pendingFocus.current = { id, offset };
  };

  const blockCss = (block: DocumentBlock): CSSProperties => {
    const base = style.elements[block.type];
    const format = block.source?.formatting ? formatFromServer(block.source.formatting, base) : base;
    const css = elementCss(format);
    // Imported chapter headings start a page even if the source relies on natural
    // pagination. The source DOCX itself is retained without a formatting rewrite.
    return block.source?.sourceId && block.type === 'heading-1' ? { ...css, breakBefore: 'column' } : css;
  };

  const handleKeyDown = (event: KeyboardEvent<HTMLElement>, index: number) => {
    const block = blocks[index];
    const element = event.currentTarget;
    const text = element.textContent ?? '';
    const offset = getCaretOffset(element) ?? text.length;

    if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'b') {
      event.preventDefault();
      controllerRef.current?.toggleBold?.();
      return;
    }

    if (event.key === 'Enter') {
      event.preventDefault();
      if (event.shiftKey) return;

      // Пустой пункт списка завершает перечисление.
      if (CONTINUES_TYPE.has(block.type) && !text.trim()) {
        onChange(blocks.map((item) => (item.id === block.id ? changeBlockType(item, 'body') : item)));
        requestFocus(block.id, 0);
        return;
      }

      const next: DocumentBlock = {
        id: newId(),
        type: CONTINUES_TYPE.has(block.type) ? block.type : 'body',
        text: text.slice(offset),
        source: block.source
          ? {
              ...sliceBlockSource({ ...block, text }, offset, text.length),
              listStartAt: null,
              bookmark: null,
              sourceBookmarks: [],
              displayNumber: null,
              formattingSourceId: block.source.sourceId ?? block.source.formattingSourceId,
              sourceId: null,
            }
          : undefined,
      };
      const updated = [...blocks];
      updated[index] = {
        ...block,
        text: text.slice(0, offset),
        source: block.source ? sliceBlockSource({ ...block, text }, 0, offset) : undefined,
      };
      updated.splice(index + 1, 0, changeBlockType(next, next.type));
      onChange(updated);
      requestFocus(next.id, 0);
      return;
    }

    if (event.key === 'Backspace' && offset === 0 && !hasSelection()) {
      if (block.type !== 'body') {
        // Сначала снимаем семантику блока, как в привычных редакторах.
        event.preventDefault();
        onChange(blocks.map((item) => (item.id === block.id ? changeBlockType(item, 'body') : item)));
        requestFocus(block.id, 0);
        return;
      }
      if (index > 0) {
        event.preventDefault();
        const previous = blocks[index - 1];
        if (
          OBJECT_TYPES.has(previous.type) ||
          previous.source?.isReadOnly ||
          block.source?.sourceBookmarks?.length
        )
          return;
        const updated = blocks.filter((item) => item.id !== block.id);
        updated[index - 1] = {
          ...previous,
          text: previous.text + text,
          source:
            previous.source || block.source ? mergeBlockSources(previous, { ...block, text }) : undefined,
        };
        onChange(updated);
        requestFocus(previous.id, previous.text.length);
      }
      return;
    }

    if (event.key === 'Delete' && offset === text.length && !hasSelection() && index < blocks.length - 1) {
      event.preventDefault();
      const next = blocks[index + 1];
      if (OBJECT_TYPES.has(next.type) || next.source?.isReadOnly || next.source?.sourceBookmarks?.length)
        return;
      const updated = blocks.filter((item) => item.id !== next.id);
      updated[index] = {
        ...block,
        text: text + next.text,
        source: block.source || next.source ? mergeBlockSources({ ...block, text }, next) : undefined,
      };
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

  const handleInput = (id: string, element: HTMLElement, insertedText?: string | null) => {
    const text = element.textContent ?? '';
    // Браузеры оставляют <br> в опустевшем блоке — убираем, чтобы работал плейсхолдер.
    if (!text && element.innerHTML) element.innerHTML = '';
    const runs = readInlineRuns(element);
    onChange(
      blocks.map((item) =>
        item.id === id
          ? {
              ...item,
              text,
              source: { ...toServerContent([item]).blocks[0], text, runs },
            }
          : item,
      ),
    );
    const offset = getCaretOffset(element);
    if (
      insertedText === '[' &&
      offset !== null &&
      text[offset - 1] === '[' &&
      blocks.find((block) => block.id === id)?.type !== 'bibliography-item'
    ) {
      const selection = window.getSelection();
      const rect = selection?.rangeCount
        ? selection.getRangeAt(0).getBoundingClientRect()
        : element.getBoundingClientRect();
      setCitation({ blockId: id, offset: offset - 1, left: rect.left, top: rect.bottom + 6 });
    }
  };

  const chooseSource = (sourceId: string, next = blocks) => {
    if (!citation || readOnly) return;
    const number = bibliographySources(next).find((source) => source.id === sourceId)?.number;
    if (!number) return;
    onChange(insertSourceCitation(next, citation.blockId, citation.offset, sourceId));
    requestFocus(citation.blockId, citation.offset + `[${number}]`.length);
    setCitation(null);
  };

  // Только простой текст: оформление задаёт стиль, а не вставленная разметка.
  const handlePaste = (event: ClipboardEvent<HTMLElement>) => {
    event.preventDefault();
    const text = event.clipboardData.getData('text/plain').replace(/\s*\n\s*/g, ' ');
    document.execCommand('insertText', false, text);
  };

  return (
    <>
      <div ref={editorRef} className={styles.editor}>
        {blocks.map((block, index) => (
          <Fragment key={block.id}>
            {OBJECT_TYPES.has(block.type) ? (
              <DocumentObject
                key={block.id}
                block={block}
                blocks={blocks}
                numbers={numbers}
                readOnly={readOnly || Boolean(block.source?.isReadOnly)}
                toc={style.tableOfContents}
                documentStyle={style}
                css={blockCss(block)}
                onFocus={() => onActiveChange(block.id)}
                onChange={(next) => onChange(blocks.map((item) => (item.id === block.id ? next : item)))}
                onRemove={() => onChange(blocks.filter((item) => item.id !== block.id))}
              />
            ) : (
              <EditableBlock
                key={block.id}
                block={block}
                number={numbers.get(block.id)}
                css={blockCss(block)}
                isActive={block.id === activeBlockId}
                hasComment={commentedIds.has(block.id)}
                isHighlighted={block.id === highlightedId}
                readOnly={readOnly || Boolean(block.source?.isReadOnly)}
                register={(element) => {
                  if (element) elements.current.set(block.id, element);
                  else elements.current.delete(block.id);
                }}
                onFocus={() => onActiveChange(block.id)}
                onInput={(element, insertedText) => handleInput(block.id, element, insertedText)}
                onCitationClick={(href) => {
                  const target = blocks.find(
                    (item) =>
                      (item.source?.bookmark && href === `#${item.source.bookmark}`) ||
                      item.source?.sourceBookmarks?.some((bookmark) => href === `#${bookmark}`),
                  );
                  if (!target) return false;
                  focusBlock(target.id, 0);
                  return true;
                }}
                onKeyDown={(event) => handleKeyDown(event, index)}
                onPaste={handlePaste}
              />
            )}
            {block.source?.pageBreakAfter && (
              <section data-document-object="page-break" aria-label="Разрыв страницы исходного DOCX" />
            )}
          </Fragment>
        ))}
      </div>
      {!readOnly && citation && (
        <SourcePicker
          target={citation}
          sources={bibliographySources(blocks)}
          onChoose={chooseSource}
          onClose={() => {
            requestFocus(citation.blockId, citation.offset + 1);
            setCitation(null);
          }}
          onCreate={(text) => {
            const next = addBibliographySource(blocks, text);
            chooseSource(next.sourceId, next.blocks);
          }}
        />
      )}
    </>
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
  onInput: (element: HTMLElement, insertedText?: string | null) => void;
  onCitationClick: (href: string) => boolean;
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
  onCitationClick,
  onKeyDown,
  onPaste,
}: EditableBlockProps) {
  const ref = useRef<HTMLDivElement>(null);

  // Содержимое неуправляемое: DOM обновляем только при программном изменении текста,
  // иначе React сбрасывал бы каретку при каждом нажатии.
  useLayoutEffect(() => {
    const element = ref.current;
    if (!element) return;
    const runs = toServerContent([block]).blocks[0].runs;
    const normalize = (items: NonNullable<typeof runs>) =>
      JSON.stringify(
        items.map((run) => ({
          text: run.text,
          link: run.link ?? null,
          bold: run.bold ?? null,
          formatting: run.formatting,
          sourceRunId: run.sourceRunId,
        })),
      );
    const expected = runs ?? (block.text ? [{ text: block.text, link: null, bold: null }] : []);
    if (normalize(readInlineRuns(element)) !== normalize(expected)) {
      const offset = getCaretOffset(element);
      element.replaceChildren(...inlineNodes(expected));
      if (offset !== null) setCaretOffset(element, offset);
    }
  }, [block]);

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
      <div
        id={`block-${block.id}`}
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
        data-keep-with-next={block.source?.keepWithNextBlock || undefined}
        data-placeholder={PLACEHOLDERS[block.type]}
        data-empty={block.text.length === 0 ? '' : undefined}
        spellCheck
        onFocus={onFocus}
        onInput={(event) => onInput(event.currentTarget, (event.nativeEvent as InputEvent).data)}
        onClick={(event) => {
          const anchor = (event.target as HTMLElement).closest('a');
          if (anchor && onCitationClick(anchor.getAttribute('href') ?? '')) event.preventDefault();
        }}
        onKeyDown={onKeyDown}
        onPaste={onPaste}
      />
    </>
  );
}
