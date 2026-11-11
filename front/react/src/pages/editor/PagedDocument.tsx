import { useLayoutEffect, useRef, useState, type CSSProperties, type MouseEvent, type ReactNode } from 'react';
import type { DocumentStyleDefinition } from '../../api/models/documents';
import { pageMetrics } from '../../documents/pageLayout';
import { clearPageSpacers, paginateEditor, type PageBox, type PageFrame } from './paginateEditor';
import { PageNumbersContext } from './pageNumbers';
import styles from './PagedDocument.module.css';

/** Ближайший предок с вертикальной прокруткой: лист прокручивается внутри рабочей области, а не окна. */
function scrollParent(node: HTMLElement): HTMLElement {
  for (let parent = node.parentElement; parent; parent = parent.parentElement) {
    if (/auto|scroll/.test(getComputedStyle(parent).overflowY) && parent.scrollHeight > parent.clientHeight) return parent;
  }
  return (document.scrollingElement as HTMLElement | null) ?? document.documentElement;
}

/** Минимально прокручивает область, если каретка после пагинации оказалась за её краем. */
function revealCaret(flow: HTMLElement, scroller: HTMLElement) {
  const active = document.activeElement;
  let rect: DOMRect | null = null;
  if ((active instanceof HTMLTextAreaElement || active instanceof HTMLInputElement) && flow.contains(active)) {
    rect = active.getBoundingClientRect();
  } else {
    const selection = window.getSelection();
    if (!selection?.rangeCount || !flow.contains(selection.focusNode)) return;
    const range = selection.getRangeAt(0).cloneRange();
    range.collapse(false);
    rect = range.getBoundingClientRect();
    // У каретки в пустом абзаце нет прямоугольника — берём сам абзац.
    if (!rect.height) {
      const node = selection.focusNode;
      rect = (node instanceof Element ? node : node?.parentElement)?.getBoundingClientRect() ?? null;
    }
  }
  const isPage = scroller === document.scrollingElement;
  const view = isPage ? { top: 0, bottom: window.innerHeight } : scroller.getBoundingClientRect();
  if (!rect || rect.height > view.bottom - view.top) return;
  const margin = 32;
  if (rect.bottom > view.bottom - margin) scroller.scrollTop += rect.bottom - view.bottom + margin;
  else if (rect.top < view.top + margin) scroller.scrollTop -= view.top + margin - rect.top;
}

const EDITING_KEYS = new Set(['Enter', 'Backspace', 'Delete']);
const MM = 96 / 25.4;
const PAGE_GAP = 24;

function toFrame(metrics: ReturnType<typeof pageMetrics>): PageFrame {
  return {
    width: metrics.width * MM,
    height: metrics.height * MM,
    bodyHeight: (metrics.height - metrics.top - metrics.bottom) * MM,
    contentWidth: (metrics.width - metrics.left - metrics.right) * MM,
  };
}

/** Номер страницы так, как он печатается: с учётом первой нумеруемой страницы и начального номера. */
function displayedNumber(physical: number, definition?: DocumentStyleDefinition) {
  const numbering = definition?.layout.pageNumbering;
  if (!numbering?.enabled) return String(physical);
  return String(physical - Number(numbering.firstNumberedPage ?? 1) + Number(numbering.startAt ?? 1));
}

const sameNumbers = (a: ReadonlyMap<string, string>, b: ReadonlyMap<string, string>) =>
  a.size === b.size && [...a].every(([id, page]) => b.get(id) === page);

/** Клики по элементам и полям ввода обрабатывают они сами; остальное — «пустое место» листа. */
const INTERACTIVE = '[contenteditable="true"], [data-document-object], [data-editor-ui], textarea, input, button, a, select, label';

export function PagedDocument({ children, definition, onClickBelowContent }: {
  children: ReactNode;
  definition?: DocumentStyleDefinition;
  /** Клик ниже последнего блока: редактор ставит курсор в последний абзац (или добавляет его после объекта). */
  onClickBelowContent?: () => void;
}) {
  const flow = useRef<HTMLDivElement>(null);
  // Перед вводом экранные разрывы страниц снимаются, и текст выше каретки поднимается на их высоту.
  // Браузер в этот момент прокручивает к «уехавшей» каретке, поэтому положение прокрутки
  // запоминается до правки и восстанавливается после повторной пагинации. Ref переживает
  // перезапуск эффекта: каждая правка меняет children.
  const scrollAnchor = useRef<{ scroller: HTMLElement; top: number; time: number } | null>(null);
  const metrics = pageMetrics(definition);
  const [pages, setPages] = useState<PageBox[]>(() => [{ top: 0, frame: toFrame(metrics) }]);
  const [blockPages, setBlockPages] = useState<ReadonlyMap<string, string>>(() => new Map());
  useLayoutEffect(() => {
    const node = flow.current;
    if (!node) return;
    let cancelled = false;
    let composing = false;
    let frame = 0;
    const rememberScroll = () => {
      const anchor = scrollAnchor.current;
      if (anchor && performance.now() - anchor.time < 400) { anchor.time = performance.now(); return; }
      const scroller = scrollParent(node);
      scrollAnchor.current = { scroller, top: scroller.scrollTop, time: performance.now() };
    };
    const mutations = new MutationObserver(() => schedule());
    const watch = () => mutations.observe(node, { subtree: true, childList: true, characterData: true, attributes: true });
    const measure = () => {
      if (cancelled || composing) return;
      mutations.disconnect();
      const anchor = scrollAnchor.current;
      const typing = anchor && performance.now() - anchor.time < 400 ? anchor : null;
      scrollAnchor.current = null;
      // Секции с другим форматом листа (`pageSetup` блока) берут размер из него, поля — из стиля.
      const frameFor = (size: string | undefined, orientation: string | undefined) => toFrame(pageMetrics(definition, {
        size: size === 'A3' ? 'A3' : 'A4',
        orientation: orientation === 'Landscape' ? 'Landscape' : 'Portrait',
      }));
      const boxes = paginateEditor(node, toFrame(pageMetrics(definition)), frameFor, PAGE_GAP);
      setPages(boxes);
      // На каком листе начинается каждый блок — для номеров страниц в оглавлении.
      const stripTop = (node.parentElement ?? node).getBoundingClientRect().top;
      const located = new Map<string, string>();
      for (const element of node.querySelectorAll<HTMLElement>('[id^="block-"]')) {
        const y = element.getBoundingClientRect().top - stripTop;
        let index = 0;
        while (index + 1 < boxes.length && boxes[index + 1].top <= y + 1) index++;
        located.set(element.id.slice('block-'.length), displayedNumber(index + 1, definition));
      }
      setBlockPages((previous) => (sameNumbers(previous, located) ? previous : located));
      if (typing) {
        typing.scroller.scrollTop = typing.top;
        revealCaret(node, typing.scroller);
      }
      watch();
    };
    const schedule = () => { cancelAnimationFrame(frame); frame = requestAnimationFrame(measure); };
    const beforeInput = () => { rememberScroll(); if (!composing) clearPageSpacers(node); };
    const keyDown = (event: KeyboardEvent) => { if (EDITING_KEYS.has(event.key)) rememberScroll(); };
    const beginComposition = () => { rememberScroll(); clearPageSpacers(node); composing = true; };
    const endComposition = () => { composing = false; rememberScroll(); schedule(); };
    let measuredWidth = node.getBoundingClientRect().width;
    const resize = new ResizeObserver(() => {
      const width = node.getBoundingClientRect().width;
      if (width !== measuredWidth) { measuredWidth = width; schedule(); }
    });
    resize.observe(node);
    watch();
    void document.fonts.ready.then(schedule);
    node.addEventListener('load', schedule, true);
    node.addEventListener('beforeinput', beforeInput, true);
    node.addEventListener('keydown', keyDown, true);
    node.addEventListener('compositionstart', beginComposition);
    node.addEventListener('compositionend', endComposition);
    schedule();
    return () => {
      cancelled = true;
      cancelAnimationFrame(frame);
      resize.disconnect();
      mutations.disconnect();
      node.removeEventListener('load', schedule, true);
      node.removeEventListener('beforeinput', beforeInput, true);
      node.removeEventListener('keydown', keyDown, true);
      node.removeEventListener('compositionstart', beginComposition);
      node.removeEventListener('compositionend', endComposition);
    };
  }, [children, definition]);
  // Полоса листов шире основного листа, если в документе есть секция альбомной ориентации или A3.
  const stripWidth = Math.max(...pages.map((page) => page.frame.width));
  const last = pages[pages.length - 1];
  const variables = {
    '--strip-width': `${stripWidth}px`,
    '--page-width': `${metrics.width}mm`, '--page-height': `${metrics.height}mm`,
    '--content-width': `${metrics.width - metrics.left - metrics.right}mm`,
    '--left': `${metrics.left}mm`, '--top': `${metrics.top}mm`,
  } as CSSProperties;
  const numbering = definition?.layout.pageNumbering;

  // Как в Google Docs: клик под текстом ставит курсор в конец, клик на полях — в ближайшую строку.
  const handleCanvasMouseDown = (event: MouseEvent<HTMLDivElement>) => {
    const node = flow.current;
    const target = event.target as HTMLElement;
    if (!node || event.button !== 0 || target.closest(INTERACTIVE)) return;
    const editables = [...node.querySelectorAll<HTMLElement>('[role="textbox"][contenteditable="true"]')];
    if (!editables.length) return;
    const blocks = [...(node.firstElementChild?.children ?? [])].filter((item) => !(item as HTMLElement).dataset.pageSpacer);
    const lastBottom = blocks.length ? blocks[blocks.length - 1].getBoundingClientRect().bottom : 0;
    event.preventDefault();
    if (event.clientY >= lastBottom) {
      onClickBelowContent?.();
      return;
    }
    const bounds = node.getBoundingClientRect();
    const x = Math.min(Math.max(event.clientX, bounds.left + 2), bounds.right - 2);
    const range = document.caretRangeFromPoint?.(x, event.clientY);
    const host = range && (range.startContainer instanceof Element ? range.startContainer : range.startContainer.parentElement)
      ?.closest<HTMLElement>('[role="textbox"][contenteditable="true"]');
    if (range && host) {
      host.focus({ preventScroll: true });
      const selection = window.getSelection();
      selection?.removeAllRanges();
      selection?.addRange(range);
      return;
    }
    // Между блоками (например, у таблицы): ближайший по вертикали абзац.
    const nearest = editables.reduce((best, item) => {
      const rect = item.getBoundingClientRect();
      const distance = Math.min(Math.abs(rect.top - event.clientY), Math.abs(rect.bottom - event.clientY));
      return distance < best.distance ? { item, distance } : best;
    }, { item: editables[0], distance: Infinity }).item;
    nearest.focus({ preventScroll: true });
  };

  return <PageNumbersContext value={blockPages}><section className={styles.container} style={variables} aria-label="Страницы документа">
    <div className={styles.viewport} onMouseDown={handleCanvasMouseDown}>
      <div className={styles.count}>Страниц: {pages.length}</div>
      <div className={styles.strip} style={{ minHeight: last.top + last.frame.height }}>
        {pages.map(({ top, frame }, index) => {
          const physical = index + 1;
          const first = Number(numbering?.firstNumberedPage ?? 1);
          const show = Boolean(numbering?.enabled) && physical >= first && (physical > 1 || Boolean(numbering?.showOnFirstPage));
          return <div key={index} className={styles.sheet} aria-hidden="true"
            style={{ top, left: (stripWidth - frame.width) / 2, width: frame.width, height: frame.height }}>
            {index < pages.length - 1 && <span className={styles.pageGap} style={{ height: PAGE_GAP }} />}
            <span className={styles.pageLabel}>Страница {physical}</span>
            {show && <span className={styles.number}>{String(numbering?.prefix ?? '')}{physical - first + Number(numbering?.startAt ?? 1)}{String(numbering?.suffix ?? '')}</span>}
          </div>;
        })}
        <div ref={flow} className={styles.flow}>{children}</div>
      </div>
    </div>
  </section></PageNumbersContext>;
}
