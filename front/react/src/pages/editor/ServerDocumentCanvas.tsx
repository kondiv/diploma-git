import { useEffect, useLayoutEffect, useRef, type RefObject } from 'react';
import type { EditorProjection } from '../../api/documentEditor';
import type { BlockEditorController } from './editorController';
import { ServerProjectionRenderer } from './ServerProjectionRenderer';
import { setCaretOffset } from './caret';
import styles from './ServerDocumentCanvas.module.css';

import type { CapturedCommand } from '../../documents/serverEditQueue';

export function ServerDocumentCanvas({ projection, readOnly, onCommand, onActiveChange, controllerRef }: {
  projection: EditorProjection | null;
  readOnly: boolean;
  onCommand: (command: CapturedCommand) => void;
  onActiveChange: (id: string) => void;
  controllerRef: RefObject<BlockEditorController | null>;
}) {
  const root = useRef<HTMLDivElement>(null);
  const renderer = useRef<ServerProjectionRenderer | null>(null);
  const callback = useRef(onCommand);
  const revision = useRef(projection?.document.commitSha);
  useLayoutEffect(() => {
    callback.current = onCommand;
    revision.current = projection?.document.commitSha;
  }, [onCommand, projection]);

  useLayoutEffect(() => {
    const node = root.current;
    if (!node) return;
    if (projection) {
      renderer.current ??= new ServerProjectionRenderer();
      renderer.current.render(node, projection);
    }
    for (const element of node.querySelectorAll<HTMLElement>('[contenteditable]')) {
      element.contentEditable = String(!readOnly && element.dataset.readonly !== 'true');
    }
    if (projection?.focusBlockId) {
      const element = projection.focusRow != null
        ? node.querySelector<HTMLElement>(`[data-cell][data-block-id="${projection.focusBlockId}"][data-row="${projection.focusRow}"][data-column="${projection.focusColumn}"][data-table-path="${projection.focusTablePath ?? ''}"]`)
        : document.getElementById(`block-${projection.focusBlockId}`);
      if (element) setCaretOffset(element, projection.focusOffset);
    }
  }, [projection, readOnly]);

  useEffect(() => () => renderer.current?.dispose(), []);

  useEffect(() => {
    const node = root.current;
    if (!node) return;
    // Считываем только координаты выделения. Текст не преобразуется в браузере.
    const selectionCommand = (action: string, text?: string | null): CapturedCommand | null => {
      const selection = window.getSelection();
      if (!selection?.rangeCount) return null;
      const range = selection.getRangeAt(0);
      const parent = range.startContainer instanceof Element ? range.startContainer : range.startContainer.parentElement;
      const element = parent?.closest<HTMLElement>('[data-document-text], [data-cell]');
      if (!element || !node.contains(element)) return null;
      const endParent = range.endContainer instanceof Element ? range.endContainer : range.endContainer.parentElement;
      const endElement = endParent?.closest<HTMLElement>('[data-document-text], [data-cell]');
      if (!endElement || !node.contains(endElement)) return null;
      if (element !== endElement && (element.hasAttribute('data-cell') || endElement.hasAttribute('data-cell'))) return null;
      const before = document.createRange();
      before.selectNodeContents(element);
      before.setEnd(range.startContainer, range.startOffset);
      const start = before.toString().length;
      const endRange = document.createRange();
      endRange.selectNodeContents(endElement);
      endRange.setEnd(range.endContainer, range.endOffset);
      return { action, blockId: element.hasAttribute('data-cell') ? element.dataset.blockId : element.id === 'block-empty' ? null : element.id.slice(6),
        tablePath: element.dataset.tablePath,
        row: element.dataset.row == null ? undefined : Number(element.dataset.row),
        column: element.dataset.column == null ? undefined : Number(element.dataset.column),
        start, end: endRange.toString().length,
        endBlockId: endElement === element ? undefined : endElement.id.slice(6), text, capturedRevision: revision.current };
    };
    const send = (action: string, text?: string | null) => {
      if (readOnly) return;
      const command = selectionCommand(action, text);
      if (command) {
        if (command.row != null) {
          const cellActions: Record<string, string> = { ReplaceText: 'ReplaceCellText', DeleteBackward: 'DeleteCellBackward', DeleteForward: 'DeleteCellForward', Split: 'ReplaceCellText' };
          if (!cellActions[action]) return;
          command.action = cellActions[action];
          if (action === 'Split') command.text = '\n';
        }
        callback.current(command);
      }
    };
    controllerRef.current = {
      focusBlock: (id, offset = Number.MAX_SAFE_INTEGER, align = 'nearest') => {
        const element = document.getElementById(`block-${id}`);
        if (!element) return;
        if (element.hasAttribute('data-document-text')) setCaretOffset(element, offset);
        else element.focus();
        element.scrollIntoView({ block: align, behavior: 'smooth' });
      },
      toggleBold: () => send('ToggleBold'),
      captureSelection: () => selectionCommand('Selection'),
    };
    const beforeInput = (event: InputEvent) => {
      const target = event.target as HTMLElement;
      if (!target.closest('[data-document-text], [data-cell]')) return;
      if (readOnly) { event.preventDefault(); return; }
      if (event.isComposing) return;
      const ordinary = ['insertText', 'deleteContentBackward', 'deleteContentForward'].includes(event.inputType);
      const command = selectionCommand(event.inputType === 'insertText' ? 'ReplaceText'
        : event.inputType === 'deleteContentBackward' ? 'DeleteBackward' : 'DeleteForward', event.data);
      const element = target.closest<HTMLElement>('[data-document-text], [data-cell]');
      const length = element?.textContent?.length ?? 0;
      const boundary = !command || command.endBlockId || (command.start === command.end
        && (event.inputType === 'deleteContentBackward' && command.start === 0
          || event.inputType === 'deleteContentForward' && command.end === length));
      if (ordinary && !boundary && command) {
        if (command.row != null) {
          command.action = event.inputType === 'insertText' ? 'ReplaceCellText'
            : event.inputType === 'deleteContentBackward' ? 'DeleteCellBackward' : 'DeleteCellForward';
        }
        // Только экранный ввод: сервер по-прежнему применяет исходные команды к runs и DOCX.
        const firstLine = element!.querySelector<HTMLElement>('[data-line]');
        if (firstLine) {
          element!.style.textAlign = firstLine.style.textAlign;
          element!.style.textIndent = firstLine.style.textIndent;
          element!.style.lineHeight = firstLine.style.lineHeight;
        }
        for (const line of element!.querySelectorAll<HTMLElement>('[data-line]')) {
          line.style.position = 'static';
          line.style.display = 'inline';
          line.style.whiteSpace = 'pre-wrap';
        }
        callback.current({ ...command, localEcho: true });
        return;
      }
      event.preventDefault();
      switch (event.inputType) {
        case 'insertText':
          send('ReplaceText', event.data);
          break;
        case 'deleteContentBackward': send('DeleteBackward'); break;
        case 'deleteContentForward': send('DeleteForward'); break;
        case 'insertParagraph':
        case 'insertLineBreak': send('Split'); break;
        case 'formatBold': send('ToggleBold'); break;
      }
    };
    const keyDown = (event: KeyboardEvent) => {
      if (!(event.target as HTMLElement).closest('[data-document-text]') || readOnly) return;
      if (event.key === 'Tab') {
        event.preventDefault();
        send(event.shiftKey ? 'Outdent' : 'Indent');
      } else if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'b') {
        event.preventDefault();
        send('ToggleBold');
      }
    };
    const paste = (event: ClipboardEvent) => {
      if (!(event.target as HTMLElement).closest('[data-document-text], [data-cell]')) return;
      event.preventDefault();
      if (!readOnly) send('ReplaceText', event.clipboardData?.getData('text/plain'));
    };
    let compositionSelection: CapturedCommand | null = null;
    const compositionStart = () => { compositionSelection = selectionCommand('ReplaceText'); };
    const compositionEnd = (event: CompositionEvent) => {
      if (!readOnly && compositionSelection && event.data) {
        callback.current({ ...compositionSelection, text: event.data });
      }
      compositionSelection = null;
    };
    node.addEventListener('compositionstart', compositionStart);
    node.addEventListener('compositionend', compositionEnd);
    node.addEventListener('beforeinput', beforeInput);
    node.addEventListener('keydown', keyDown);
    node.addEventListener('paste', paste);
    return () => {
      node.removeEventListener('compositionstart', compositionStart);
      node.removeEventListener('compositionend', compositionEnd);
      node.removeEventListener('beforeinput', beforeInput);
      node.removeEventListener('keydown', keyDown);
      node.removeEventListener('paste', paste);
    };
  }, [controllerRef, readOnly]);

  return <section className={styles.viewport} aria-label="Страницы документа">
    {!projection && <p role="status">Загрузка серверного представления…</p>}
    <div ref={root} className={styles.canvas}
      onFocus={event => {
        const block = (event.target as HTMLElement).closest<HTMLElement>('[id^="block-"]');
        if (block) onActiveChange(block.id.slice(6));
      }}
      onClick={event => {
        const target = event.target as HTMLElement;
        const object = target.closest<HTMLElement>('[data-document-object]');
        if (object) {
          onActiveChange(object.id.slice(6));
          const controls = object.querySelector<HTMLElement>('[data-object-controls]');
          if (controls && !readOnly) controls.hidden = false;
        }
        const button = target.closest<HTMLElement>('[data-edit-action]');
        if (button && !readOnly) onCommand({ action: button.dataset.editAction!, blockId: button.dataset.blockId,
          imageIndex: Number(button.dataset.imageIndex ?? 0), tablePath: button.dataset.tablePath, row: Number(button.dataset.row ?? 0), column: Number(button.dataset.column ?? 0) });
      }}
      onChange={event => {
        const input = event.target as HTMLInputElement;
        const file = input.files?.[0];
        if (readOnly || !input.hasAttribute('data-cell-image') || !file) return;
        const reader = new FileReader();
        reader.onload = () => onCommand({ action: 'AddCellImage', blockId: input.dataset.blockId,
          tablePath: input.dataset.tablePath, row: Number(input.dataset.row), column: Number(input.dataset.column),
          imageDataBase64: String(reader.result).split(',')[1], contentType: file.type, text: file.name });
        reader.readAsDataURL(file);
      }}
      onBlur={event => {
        if (readOnly) return;
        const element = event.target as HTMLElement;
        if (element.matches('[data-edit-field]')) {
          const input = element as HTMLInputElement;
          onCommand({ action: input.dataset.editField!, blockId: input.dataset.blockId,
            caption: input.value, text: input.value, widthMm: input.type === 'number' ? Number(input.value) : undefined,
            value: input.type === 'number' ? Number(input.value) : undefined,
            tablePath: input.dataset.tablePath, row: Number(input.dataset.row ?? 0), column: Number(input.dataset.column ?? 0) });
        }
      }} />
  </section>;
}
