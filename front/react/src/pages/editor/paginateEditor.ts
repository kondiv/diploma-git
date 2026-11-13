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
    const element = (node instanceof Element ? node : node.parentElement)?.closest<HTMLElement>('[contenteditable="true"]');
    if (!element || !flow.contains(element)) return null;
    const range = document.createRange();
    range.selectNodeContents(element);
    range.setEnd(node, offset);
    return { element, offset: range.toString().length };
  };
  const anchor = point(selection.anchorNode, selection.anchorOffset);
  const focus = point(selection.focusNode, selection.focusOffset);
  return anchor && focus ? () => selection.setBaseAndExtent(...textPoint(anchor.element, anchor.offset), ...textPoint(focus.element, focus.offset)) : null;
}

function spacer(height: number) {
  const node = document.createElement('span');
  node.dataset.pageSpacer = '';
  node.contentEditable = 'false';
  node.setAttribute('aria-hidden', 'true');
  Object.assign(node.style, { display: 'block', height: `${Math.max(0, height)}px`, margin: '0', padding: '0', border: '0', background: 'white', pointerEvents: 'none', userSelect: 'none' });
  return node;
}

/** Find the first text character on a line which does not fit on this page. */
function overflowingText(element: HTMLElement, bottom: number, lineHeight: number, leadingTop: number): Range | null {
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

/** Геометрия листа в пикселях. Поля сверху и слева у всех секций одинаковые — они берутся из стиля. */
export interface PageFrame {
  width: number;
  height: number;
  bodyHeight: number;
  contentWidth: number;
}

/** Лист на экране: `top` — от верха полосы листов. */
export interface PageBox {
  top: number;
  frame: PageFrame;
}

type FrameFor = (size: string | undefined, orientation: string | undefined) => PageFrame;

/**
 * Блок с `data-page-orientation` начинает секцию: новый лист своего формата. Абзацы секции получают
 * ширину её листа и сдвиг относительно основной колонки (листы выровнены по центру полосы).
 */
function placeInFrame(element: HTMLElement, base: PageFrame, frame: PageFrame) {
  const shift = (base.width - frame.width) / 2;
  const extra = frame.contentWidth - base.contentWidth;
  if (Math.abs(shift) < 0.5 && Math.abs(extra) < 0.5) {
    // Метка — пустой атрибут data-page-frame: проверяем наличие, а не значение.
    if (element.dataset.pageFrame !== undefined) {
      element.style.left = '';
      element.style.width = '';
      delete element.dataset.pageFrame;
    }
    return;
  }
  const css = getComputedStyle(element);
  element.style.left = `${shift}px`;
  element.style.width = `calc(100% + ${extra}px - ${css.marginLeft} - ${css.marginRight})`;
  element.dataset.pageFrame = '';
}

export function paginateEditor(flow: HTMLElement, base: PageFrame, frameFor: FrameFor, gapHeight: number): PageBox[] {
  const restore = savedSelection(flow);
  flow.querySelectorAll(SPACER).forEach((node) => node.remove());
  flow.normalize();
  const editor = flow.firstElementChild;
  if (!editor) return [{ top: 0, frame: base }];
  // Removing/inserting gaps can scroll a focused editor. Never cache viewport coordinates
  // across those mutations: page positions are relative to the document, not the window.
  const origin = () => editor.getBoundingClientRect().top;
  // Отсчёт ведётся от начала текста первого листа; поле сверху у всех листов одинаковое,
  // поэтому начало текста листа совпадает с `pages[n].top`.
  const pages: PageBox[] = [{ top: 0, frame: base }];
  let page = 0;
  let frame = base;
  const bodyEnd = (index: number) => pages[index].top + pages[index].frame.bodyHeight;
  const addPage = (next: PageFrame) => {
    const last = pages[pages.length - 1];
    pages.push({ top: last.top + last.frame.height + gapHeight, frame: next });
  };
  const top = (element: Element) => element.getBoundingClientRect().top - origin();
  const nextPage = (element: HTMLElement, next = frame) => {
    addPage(next);
    const gap = spacer(pages[page + 1].top - top(element));
    element.before(gap);
    // Collapsing paragraph margins must not change the actual start position.
    gap.style.height = `${Math.max(0, parseFloat(gap.style.height) + pages[page + 1].top - top(element))}px`;
    page++;
  };
  for (const element of [...editor.children] as HTMLElement[]) {
    if (element.matches(SPACER)) continue;
    if (element.dataset.pageOrientation) {
      frame = frameFor(element.dataset.pageSize, element.dataset.pageOrientation);
      placeInFrame(element, base, frame);
      if (element === editor.firstElementChild) pages[0].frame = frame;
      else nextPage(element);
    } else {
      placeInFrame(element, base, frame);
    }
    const bodyHeight = frame.bodyHeight;
    const css = getComputedStyle(element);
    const height = element.getBoundingClientRect().height;
    const firstLineHeight = parseFloat(css.lineHeight) || parseFloat(css.fontSize) * 1.5;
    const orphans = Number(css.orphans) || 1;
    const remaining = bodyEnd(page) - top(element);
    const isObject = Boolean(element.dataset.documentObject);
    if (element.dataset.documentObject === 'page-break') { nextPage(element); continue; }
    const keepWhole = isObject || css.breakInside === 'avoid-column';
    const following = element.nextElementSibling;
    const keepNextHeight = css.breakAfter === 'avoid-column' && following
      ? Math.min(following.getBoundingClientRect().height, firstLineHeight) : 0;
    if ((css.breakBefore === 'column' || keepWhole && height <= bodyHeight && height + keepNextHeight > remaining
        || Math.min(height, firstLineHeight * orphans) + keepNextHeight > remaining) && element !== editor.firstElementChild
        && top(element) > pages[page].top + 0.5) nextPage(element);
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
        const bottom = origin() + bodyEnd(page);
        let range = overflowingText(element, bottom, firstLineHeight, leadingTop);
        if (!range) break;
        if (range.getBoundingClientRect().height > bodyHeight) break;
        const tail = range.cloneRange();
        tail.setEnd(element, element.childNodes.length);
        const overflowTop = range.getBoundingClientRect().top;
        const tailLines = new Set([...tail.getClientRects()].filter(rect => rect.width > 0 && rect.top >= overflowTop - 0.5)
          .map(rect => Math.round(rect.top * 10))).size;
        const missingWidows = (Number(css.widows) || 1) - tailLines;
        if (missingWidows > 0) {
          const earlier = overflowingText(element, bottom - missingWidows * firstLineHeight, firstLineHeight, leadingTop);
          if (earlier && earlier.getBoundingClientRect().top >= origin() + pages[page].top + orphans * firstLineHeight)
            range = earlier;
        }
        const lineTop = range.getBoundingClientRect().top - leadingTop - origin();
        addPage(frame);
        const nextStart = pages[page + 1].top;
        const gap = spacer(nextStart - lineTop);
        range.collapse(true);
        range.insertNode(gap);
        const after = document.createRange();
        after.setStartAfter(gap);
        after.setEnd(element, element.childNodes.length);
        const currentOrigin = origin();
        const first = [...after.getClientRects()].find((rect) => rect.height > 0 && rect.top >= currentOrigin + lineTop);
        if (first) gap.style.height = `${Math.max(0, parseFloat(gap.style.height) + nextStart - (first.top - leadingTop - currentOrigin))}px`;
        page++;
      }
    } else if (element.dataset.documentObject === 'table') {
      // Разрыв ставится только между строками верхнего уровня: вложенная таблица переносится вместе со своей ячейкой.
      for (const row of [...(element.querySelector('table')?.tBodies[0]?.rows ?? [])]) {
        const rect = row.getBoundingClientRect();
        const currentOrigin = origin();
        if (rect.height <= bodyHeight && rect.bottom - currentOrigin > bodyEnd(page) + 0.5) {
          addPage(frame);
          const gapRow = document.createElement('tr');
          gapRow.dataset.pageSpacer = '';
          gapRow.setAttribute('aria-hidden', 'true');
          const cell = gapRow.insertCell();
          cell.colSpan = row.cells.length;
          cell.style.cssText = `height:${Math.max(0, pages[page + 1].top - (rect.top - currentOrigin))}px;padding:0;border:0`;
          row.before(gapRow);
          page++;
        }
      }
    }
  }
  restore?.();
  // Последний лист должен вместить весь поток, включая нижние отступы абзацев (как и прежде: в координатах полосы).
  const flowHeight = flow.getBoundingClientRect().height;
  while (pages[pages.length - 1].top + pages[pages.length - 1].frame.height + gapHeight < flowHeight - 0.5 && pages.length < 2000) {
    addPage(frame);
  }
  return pages;
}

/** Let native deletion/IME operate on logical text, without non-editable layout nodes. */
export function clearPageSpacers(flow: HTMLElement) {
  const restore = savedSelection(flow);
  flow.querySelectorAll(SPACER).forEach((node) => node.remove());
  restore?.();
}
