import type { DocumentComment } from '../../api/documents';
import type { DocumentBlock } from '../../demo/types';

/** Фрагмент текста блока: `[start, end)` в символах `block.text`. */
export interface TextAnchor {
  blockId: string;
  start: number;
  end: number;
}

/**
 * Где комментарий сейчас в тексте. Повторяет перепривязку сервера при сохранении: фрагмент на прежнем
 * месте или единственное вхождение сохранённого текста в том же блоке; иначе якорь потерян.
 */
export function anchorComment(comment: DocumentComment, blocks: DocumentBlock[]): TextAnchor | null {
  if (comment.isAnchorStale || comment.isDeleted) return null;
  const block = blocks.find((item) => item.id === comment.blockId);
  if (!block) return null;
  const snapshot = comment.selectedTextSnapshot;
  if (block.text.slice(comment.rangeStart, comment.rangeEnd) === snapshot) {
    return { blockId: block.id, start: comment.rangeStart, end: comment.rangeEnd };
  }
  const first = block.text.indexOf(snapshot);
  if (first < 0 || block.text.indexOf(snapshot, first + 1) >= 0) return null;
  return { blockId: block.id, start: first, end: first + snapshot.length };
}

const blockElement = (blockId: string) => document.getElementById(`block-${blockId}`);

/** Позиция в тексте элемента; экранные разрывы страниц текста не содержат и не сдвигают смещения. */
function textPoint(element: HTMLElement, offset: number): [Node, number] {
  const walker = document.createTreeWalker(element, NodeFilter.SHOW_TEXT);
  let remaining = offset;
  let last: Text | null = null;
  for (let node = walker.nextNode() as Text | null; node; node = walker.nextNode() as Text | null) {
    if (remaining <= node.length) return [node, remaining];
    remaining -= node.length;
    last = node;
  }
  return last ? [last, last.length] : [element, element.childNodes.length];
}

export function rangeForAnchor(anchor: TextAnchor): Range | null {
  const element = blockElement(anchor.blockId);
  if (!element) return null;
  const range = document.createRange();
  range.setStart(...textPoint(element, anchor.start));
  range.setEnd(...textPoint(element, anchor.end));
  return range;
}

/** Выделение пользователя внутри одного текстового абзаца — в смещениях его текста. */
export function selectionAnchor(root: HTMLElement | null): (TextAnchor & { text: string }) | null {
  const selection = window.getSelection();
  if (!root || !selection || selection.rangeCount === 0 || selection.isCollapsed) return null;
  const range = selection.getRangeAt(0);
  const block = (node: Node) =>
    (node instanceof Element ? node : node.parentElement)?.closest<HTMLElement>(
      '[role="textbox"][id^="block-"]',
    ) ?? null;
  const element = block(range.startContainer);
  if (!element || element !== block(range.endContainer) || !root.contains(element)) return null;
  const offset = (node: Node, position: number) => {
    const before = document.createRange();
    before.selectNodeContents(element);
    before.setEnd(node, position);
    return before.toString().length;
  };
  const start = offset(range.startContainer, range.startOffset);
  const end = offset(range.endContainer, range.endOffset);
  const text = (element.textContent ?? '').slice(start, end);
  if (end <= start || !text.trim()) return null;
  return { blockId: element.id.slice('block-'.length), start, end, text };
}

/** Положение каретки (схлопнутого выделения) в тексте абзаца — чтобы клик по подсветке выбирал комментарий. */
export function caretPosition(root: HTMLElement | null): { blockId: string; offset: number } | null {
  const selection = window.getSelection();
  if (!root || !selection || selection.rangeCount === 0 || !selection.isCollapsed) return null;
  const range = selection.getRangeAt(0);
  const element = (
    range.startContainer instanceof Element ? range.startContainer : range.startContainer.parentElement
  )?.closest<HTMLElement>('[role="textbox"][id^="block-"]');
  if (!element || !root.contains(element)) return null;
  const before = document.createRange();
  before.selectNodeContents(element);
  before.setEnd(range.startContainer, range.startOffset);
  return { blockId: element.id.slice('block-'.length), offset: before.toString().length };
}

const ALL = 'branched-comment';
const ACTIVE = 'branched-comment-active';

/** CSS Custom Highlight API подсвечивает точный фрагмент, не меняя DOM редактируемого текста. */
export const supportsTextHighlights = () =>
  typeof CSS !== 'undefined' && 'highlights' in CSS && typeof Highlight !== 'undefined';

export function paintCommentHighlights(anchors: TextAnchor[], active: TextAnchor | null) {
  if (!supportsTextHighlights()) return;
  const ranges = anchors.map(rangeForAnchor).filter((range): range is Range => range !== null);
  const activeRange = active ? rangeForAnchor(active) : null;
  CSS.highlights.set(ALL, new Highlight(...ranges));
  if (activeRange) CSS.highlights.set(ACTIVE, new Highlight(activeRange));
  else CSS.highlights.delete(ACTIVE);
}

export function clearCommentHighlights() {
  if (!supportsTextHighlights()) return;
  CSS.highlights.delete(ALL);
  CSS.highlights.delete(ACTIVE);
}

function scrollParent(node: HTMLElement): HTMLElement {
  for (let parent = node.parentElement; parent; parent = parent.parentElement) {
    if (/auto|scroll/.test(getComputedStyle(parent).overflowY) && parent.scrollHeight > parent.clientHeight)
      return parent;
  }
  return (document.scrollingElement as HTMLElement | null) ?? document.documentElement;
}

/** Прокручивает лист так, чтобы фрагмент оказался в верхней трети области — а не начало длинного абзаца. */
export function scrollToAnchor(anchor: TextAnchor) {
  const element = blockElement(anchor.blockId);
  const range = rangeForAnchor(anchor);
  if (!element || !range) return;
  const scroller = scrollParent(element);
  const rect = range.getBoundingClientRect();
  const view =
    scroller === document.scrollingElement
      ? { top: 0, height: window.innerHeight }
      : scroller.getBoundingClientRect();
  if (rect.top >= view.top + 40 && rect.bottom <= view.top + view.height - 40) return;
  scroller.scrollBy({ top: rect.top - view.top - view.height / 3, behavior: 'smooth' });
}
