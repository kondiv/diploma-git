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

/** Ставит каретку на смещение `offset` в тексте элемента. */
export function setCaretOffset(element: HTMLElement, offset: number) {
  // Прокрутку к каретке выполняют вызывающий код и пагинатор: фокус длинного абзаца
  // иначе выравнивал бы страницу по его верхнему краю.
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
