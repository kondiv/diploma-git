// Распределяет блоки редактора по страницам с учётом их размеров и правил переноса.
/** Screen-only gaps. They contain no text and never enter the document DTO or DOCX. */
const SPACER = '[data-page-spacer]';

function textPoint(element: HTMLElement, offset: number): [Node, number] {
  const walker = document.createTreeWalker(element, NodeFilter.SHOW_TEXT);
  for (let node = walker.nextNode(); node; node = walker.nextNode()) {
    const length = node.textContent?.length ?? 0;
    if (offset <= length) return [node, offset];
    offset -= length;
  }
  return [element, element.childNodes.length];
}

function savedSelection(flow: HTMLElement) {
  const selection = window.getSelection();
  if (!selection?.anchorNode || !selection.focusNode) return null;
  const point = (node: Node, offset: number) => {
    const element = (node instanceof Element ? node : node.parentElement)?.closest<HTMLElement>(
      '[contenteditable="true"]',
    );
    if (!element || !flow.contains(element)) return null;
    const range = document.createRange();
    range.selectNodeContents(element);
    range.setEnd(node, offset);
    return { element, offset: range.toString().length };
  };
  const anchor = point(selection.anchorNode, selection.anchorOffset);
  const focus = point(selection.focusNode, selection.focusOffset);
  return anchor && focus
    ? () =>
        selection.setBaseAndExtent(
          ...textPoint(anchor.element, anchor.offset),
          ...textPoint(focus.element, focus.offset),
        )
    : null;
}

function spacer(height: number) {
  const node = document.createElement('span');
  node.dataset.pageSpacer = '';
  node.contentEditable = 'false';
  node.setAttribute('aria-hidden', 'true');
  Object.assign(node.style, {
    display: 'block',
    height: `${Math.max(0, height)}px`,
    margin: '0',
    padding: '0',
    border: '0',
    background: 'white',
    pointerEvents: 'none',
    userSelect: 'none',
  });
  return node;
}

/** Find the first text character on a line which does not fit on this page. */
function overflowingText(
  element: HTMLElement,
  bottom: number,
  lineHeight: number,
  leadingTop: number,
): Range | null {
  // Range rects describe glyphs, not the CSS line box. Leading must fit as well.
  const overflows = (rect: DOMRect) => rect.top - leadingTop + lineHeight > bottom + 0.5;
  const walker = document.createTreeWalker(element, NodeFilter.SHOW_TEXT);
  for (let node = walker.nextNode(); node; node = walker.nextNode()) {
    const length = node.textContent?.length ?? 0;
    if (!length) continue;
    const range = document.createRange();
    range.selectNodeContents(node);
    if (![...range.getClientRects()].some(overflows)) continue;
    let low = 0;
    let high = length;
    while (low < high) {
      const mid = Math.floor((low + high) / 2);
      range.setStart(node, mid);
      range.setEnd(node, mid + 1);
      if (overflows(range.getBoundingClientRect())) high = mid;
      else low = mid + 1;
    }
    range.setStart(node, low);
    range.setEnd(node, Math.min(low + 1, length));
    return range;
  }
  return null;
}

export function paginateEditor(flow: HTMLElement, bodyHeight: number, pageStride: number): number {
  const restore = savedSelection(flow);
  flow.querySelectorAll(SPACER).forEach((node) => node.remove());
  flow.normalize();
  const editor = flow.firstElementChild;
  if (!editor) return 1;
  // Reset only screen sizing before measuring a new layout; the DOCX dimensions stay intact.
  editor.querySelectorAll<HTMLElement>('[data-document-object="image"] img').forEach((image) => {
    image.style.maxWidth = '100%';
  });
  const figureBottom = (element: HTMLElement) => {
    const last =
      element.dataset.keepWithNext && element.nextElementSibling instanceof HTMLElement
        ? element.nextElementSibling
        : element;
    return last.getBoundingClientRect().bottom + (parseFloat(getComputedStyle(last).marginBottom) || 0);
  };
  // Removing/inserting gaps can scroll a focused editor. Never cache viewport coordinates
  // across those mutations: page positions are relative to the document, not the window.
  const origin = () => editor.getBoundingClientRect().top;
  let page = 0;
  const top = (element: Element) => element.getBoundingClientRect().top - origin();
  const nextPage = (element: HTMLElement) => {
    const gap = spacer((page + 1) * pageStride - top(element));
    element.before(gap);
    // Collapsing paragraph margins must not change the actual start position.
    gap.style.height = `${Math.max(0, parseFloat(gap.style.height) + (page + 1) * pageStride - top(element))}px`;
    page++;
  };
  for (const element of [...editor.children] as HTMLElement[]) {
    if (element.matches(SPACER)) continue;
    if (element.dataset.documentObject === 'image') {
      const image = element.querySelector<HTMLElement>('img');
      if (image) {
        const rect = image.getBoundingClientRect();
        const captionHeight = figureBottom(element) - element.getBoundingClientRect().top - rect.height;
        const available = Math.max(1, bodyHeight - captionHeight);
        if (rect.height > available) image.style.maxWidth = `${(rect.width * available) / rect.height}px`;
      }
    }
    const css = getComputedStyle(element);
    const height = element.getBoundingClientRect().height;
    const firstLineHeight = parseFloat(css.lineHeight) || parseFloat(css.fontSize) * 1.5;
    const orphans = Number(css.orphans) || 1;
    const remaining = page * pageStride + bodyHeight - top(element);
    const isObject = Boolean(element.dataset.documentObject);
    if (element.dataset.documentObject === 'page-break') {
      nextPage(element);
      continue;
    }
    const keepWhole = isObject || css.breakInside === 'avoid-column';
    const following = element.nextElementSibling;
    const keepNextHeight = element.dataset.keepWithNext
      ? Math.max(0, figureBottom(element) - element.getBoundingClientRect().bottom)
      : css.breakAfter === 'avoid-column' && following
        ? Math.min(following.getBoundingClientRect().height, firstLineHeight)
        : 0;
    if (
      (css.breakBefore === 'column' ||
        (keepWhole && height <= bodyHeight && height + keepNextHeight > remaining) ||
        Math.min(height, firstLineHeight * orphans) + keepNextHeight > remaining) &&
      element !== editor.firstElementChild &&
      top(element) > page * pageStride + 0.5
    )
      nextPage(element);
    if (!isObject) {
      const firstText = document.createTreeWalker(element, NodeFilter.SHOW_TEXT).nextNode();
      const firstCharacter = document.createRange();
      let leadingTop = 0;
      if (firstText?.textContent?.length) {
        firstCharacter.setStart(firstText, 0);
        firstCharacter.setEnd(firstText, 1);
        leadingTop = firstCharacter.getBoundingClientRect().top - element.getBoundingClientRect().top;
      }
      // A single logical paragraph can span any number of pages; its runs and ID stay intact.
      for (let safety = 0; safety < 2000; safety++) {
        const bottom = origin() + page * pageStride + bodyHeight;
        let range = overflowingText(element, bottom, firstLineHeight, leadingTop);
        if (!range) break;
        if (range.getBoundingClientRect().height > bodyHeight) break;
        const tail = range.cloneRange();
        tail.setEnd(element, element.childNodes.length);
        const overflowTop = range.getBoundingClientRect().top;
        const tailLines = new Set(
          [...tail.getClientRects()]
            .filter((rect) => rect.width > 0 && rect.top >= overflowTop - 0.5)
            .map((rect) => Math.round(rect.top * 10)),
        ).size;
        const missingWidows = (Number(css.widows) || 1) - tailLines;
        if (missingWidows > 0) {
          const earlier = overflowingText(
            element,
            bottom - missingWidows * firstLineHeight,
            firstLineHeight,
            leadingTop,
          );
          if (
            earlier &&
            earlier.getBoundingClientRect().top >= origin() + page * pageStride + orphans * firstLineHeight
          )
            range = earlier;
        }
        const lineTop = range.getBoundingClientRect().top - leadingTop - origin();
        const nextStart = (page + 1) * pageStride;
        const gap = spacer(nextStart - lineTop);
        range.collapse(true);
        range.insertNode(gap);
        const after = document.createRange();
        after.setStartAfter(gap);
        after.setEnd(element, element.childNodes.length);
        const currentOrigin = origin();
        const first = [...after.getClientRects()].find(
          (rect) => rect.height > 0 && rect.top >= currentOrigin + lineTop,
        );
        if (first)
          gap.style.height = `${Math.max(0, parseFloat(gap.style.height) + nextStart - (first.top - leadingTop - currentOrigin))}px`;
        page++;
      }
    } else if (element.dataset.documentObject === 'table') {
      for (const row of element.querySelectorAll('tr')) {
        const rect = row.getBoundingClientRect();
        const currentOrigin = origin();
        if (rect.height <= bodyHeight && rect.bottom - currentOrigin > page * pageStride + bodyHeight + 0.5) {
          const gapRow = document.createElement('tr');
          gapRow.dataset.pageSpacer = '';
          gapRow.setAttribute('aria-hidden', 'true');
          const cell = gapRow.insertCell();
          cell.colSpan = row.cells.length;
          cell.style.cssText = `height:${Math.max(0, (page + 1) * pageStride - (rect.top - currentOrigin))}px;padding:0;border:0`;
          row.before(gapRow);
          page++;
        }
      }
    }
  }
  restore?.();
  return Math.max(page + 1, Math.ceil((flow.getBoundingClientRect().height - 0.5) / pageStride));
}

/** Let native deletion/IME operate on logical text, without non-editable layout nodes. */
export function clearPageSpacers(flow: HTMLElement) {
  const restore = savedSelection(flow);
  flow.querySelectorAll(SPACER).forEach((node) => node.remove());
  restore?.();
}
