// Редактирует исходный текст ячейки; визуальные строки применяются из серверной карты страниц.
import { useLayoutEffect, useRef, type CSSProperties } from 'react';
import { getCaretOffset, setCaretOffset } from './caret';

interface EditableTableCellProps {
  value: string;
  label: string;
  style: CSSProperties;
  readOnly: boolean;
  columnIndex: number;
  onChange: (value: string) => void;
}

export function EditableTableCell({
  value,
  label,
  style,
  readOnly,
  columnIndex,
  onChange,
}: EditableTableCellProps) {
  const ref = useRef<HTMLDivElement>(null);

  useLayoutEffect(() => {
    const element = ref.current;
    if (element && element.textContent !== value) {
      const offset = getCaretOffset(element);
      element.textContent = value;
      if (offset !== null) setCaretOffset(element, offset);
    }
  }, [value]);

  const commit = (element: HTMLElement) => {
    const text = element.textContent ?? '';
    const limited = text.slice(0, 10000);
    if (limited !== text) {
      element.textContent = limited;
      setCaretOffset(element, limited.length);
    }
    onChange(limited);
  };

  const insertText = (element: HTMLElement, value: string) => {
    const selection = window.getSelection();
    if (!selection?.rangeCount) return;
    const range = selection.getRangeAt(0);
    if (!element.contains(range.commonAncestorContainer)) return;
    range.deleteContents();
    const text = document.createTextNode(value);
    range.insertNode(text);
    range.setStart(text, text.length);
    range.collapse(true);
    selection.removeAllRanges();
    selection.addRange(range);
    commit(element);
  };

  return (
    <div
      ref={ref}
      role="textbox"
      aria-label={label}
      aria-readonly={readOnly || undefined}
      aria-multiline="true"
      contentEditable={!readOnly}
      suppressContentEditableWarning
      data-table-cell={columnIndex}
      style={{ ...style, whiteSpace: 'pre-wrap', minHeight: '1lh' }}
      onInput={(event) => commit(event.currentTarget)}
      onKeyDown={(event) => {
        if (event.key === 'Enter' && !event.nativeEvent.isComposing && !readOnly) {
          event.preventDefault();
          insertText(event.currentTarget, '\n');
        }
      }}
      onPaste={(event) => {
        if (!readOnly) {
          event.preventDefault();
          insertText(event.currentTarget, event.clipboardData.getData('text/plain'));
        }
      }}
    />
  );
}
