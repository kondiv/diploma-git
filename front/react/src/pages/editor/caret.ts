// Управляет кареткой без неявной прокрутки страницы при восстановлении выделения.
/** Позиция каретки как смещение в тексте элемента; `null`, если выделение вне элемента. */
export function getCaretOffset(element: HTMLElement): number | null {
  const selection = window.getSelection();
  if (!selection || selection.rangeCount === 0) return null;
  const range = selection.getRangeAt(0);
  if (!element.contains(range.startContainer)) return null;

  const before = range.cloneRange();
  before.selectNodeContents(element);
  before.setEnd(range.startContainer, range.startOffset);
  return before.toString().length;
}

/** Есть ли выделенный фрагмент (а не просто каретка). */
export function hasSelection() {
  const selection = window.getSelection();
  return Boolean(selection && !selection.isCollapsed);
}

/** Прокручивает к каретке, а не к началу абзаца, который может занимать несколько страниц. */
export function scrollCaretIntoView(element: HTMLElement) {
  const selection = window.getSelection();
  if (!selection?.rangeCount || !element.contains(selection.anchorNode)) return;
  const range = selection.getRangeAt(0);
  for (let parent = element.parentElement; parent; parent = parent.parentElement) {
    const isDocument = parent === document.scrollingElement;
    if (!isDocument && !/auto|scroll|overlay/.test(getComputedStyle(parent).overflowY)) continue;
    if (parent.scrollHeight <= parent.clientHeight) continue;
    const measuredCaret = range.getBoundingClientRect();
    const caret = measuredCaret.height > 0 ? measuredCaret : fallbackCaretBounds(element);
    if (caret.height === 0) return;
    const bounds = parent.getBoundingClientRect();
    const top = isDocument ? 0 : bounds.top + parent.clientTop;
    const bottom = top + parent.clientHeight;
    if (caret.top < top + 8) parent.scrollTop -= top + 8 - caret.top;
    else if (caret.bottom > bottom - 8) parent.scrollTop += caret.bottom - bottom + 8;
  }
}

// Chromium может вернуть нулевой Range для строки вне экрана. Берём уже размещённую
// сервером строку, содержащую смещение каретки; новые границы страниц здесь не вычисляются.
function fallbackCaretBounds(element: HTMLElement) {
  let offset = getCaretOffset(element) ?? 0;
  let target = element;
  for (const line of element.querySelectorAll<HTMLElement>(':scope > [data-server-line]')) {
    const length = line.textContent?.length ?? 0;
    target = line;
    if (offset <= length) break;
    offset -= length;
  }
  const bounds = target.getBoundingClientRect();
  const height = Number.parseFloat(getComputedStyle(target).lineHeight) || Math.min(bounds.height, 24);
  return { top: bounds.top, bottom: bounds.top + height, height };
}

/** Ставит каретку на смещение `offset` в тексте элемента. */
export function setCaretOffset(element: HTMLElement, offset: number) {
  element.focus({ preventScroll: true });
  const selection = window.getSelection();
  if (!selection) return;

  const walker = document.createTreeWalker(element, NodeFilter.SHOW_TEXT);
  let remaining = offset;
  let node = walker.nextNode();
  while (node) {
    const length = node.textContent?.length ?? 0;
    if (remaining <= length) {
      const range = document.createRange();
      range.setStart(node, remaining);
      range.collapse(true);
      selection.removeAllRanges();
      selection.addRange(range);
      return;
    }
    remaining -= length;
    node = walker.nextNode();
  }

  // Пустой элемент или смещение за концом — ставим в конец.
  const range = document.createRange();
  range.selectNodeContents(element);
  range.collapse(false);
  selection.removeAllRanges();
  selection.addRange(range);
}
