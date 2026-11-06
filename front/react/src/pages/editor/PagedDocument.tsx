import { useLayoutEffect, useRef, useState, type CSSProperties, type ReactNode } from 'react';
import type { DocumentStyleDefinition } from '../../api/models/documents';
import { pageMetrics } from '../../documents/pageLayout';
import { clearPageSpacers, paginateEditor } from './paginateEditor';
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

export function PagedDocument({ children, definition }: { children: ReactNode; definition?: DocumentStyleDefinition }) {
  const flow = useRef<HTMLDivElement>(null);
  // Перед вводом экранные разрывы страниц снимаются, и текст выше каретки поднимается на их высоту.
  // Браузер в этот момент прокручивает к «уехавшей» каретке, поэтому положение прокрутки
  // запоминается до правки и восстанавливается после повторной пагинации. Ref переживает
  // перезапуск эффекта: каждая правка меняет children.
  const scrollAnchor = useRef<{ scroller: HTMLElement; top: number; time: number } | null>(null);
  const [pages, setPages] = useState(1);
  const metrics = pageMetrics(definition);
  const gap = 24;
  const mm = 96 / 25.4;
  const bodyHeight = (metrics.height - metrics.top - metrics.bottom) * mm;
  const stride = metrics.height * mm + gap;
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
      setPages(paginateEditor(node, bodyHeight, stride));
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
  }, [children, bodyHeight, stride]);
  const variables = {
    '--page-width': `${metrics.width}mm`, '--page-height': `${metrics.height}mm`,
    '--content-width': `${metrics.width - metrics.left - metrics.right}mm`,
    '--left': `${metrics.left}mm`, '--top': `${metrics.top}mm`,
  } as CSSProperties;
  const numbering = definition?.layout.pageNumbering;
  return <section className={styles.container} style={variables} aria-label="Страницы документа">
    <div className={styles.viewport}>
      <div className={styles.count}>Страниц: {pages}</div>
      <div className={styles.strip} style={{ minHeight: pages * metrics.height * mm + (pages - 1) * gap }}>
        {Array.from({ length: pages }, (_, index) => {
          const physical = index + 1;
          const first = Number(numbering?.firstNumberedPage ?? 1);
          const show = Boolean(numbering?.enabled) && physical >= first && (physical > 1 || Boolean(numbering?.showOnFirstPage));
          return <div key={index} className={styles.sheet} style={{ top: index * stride }} aria-hidden="true">
            {index < pages - 1 && <span className={styles.pageGap} style={{ height: gap }} />}
            <span className={styles.pageLabel}>Страница {physical}</span>
            {show && <span className={styles.number}>{String(numbering?.prefix ?? '')}{physical - first + Number(numbering?.startAt ?? 1)}{String(numbering?.suffix ?? '')}</span>}
          </div>;
        })}
        <div ref={flow} className={styles.flow}>{children}</div>
      </div>
    </div>
  </section>;
}
