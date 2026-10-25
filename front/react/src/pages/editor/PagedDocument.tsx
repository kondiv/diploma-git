import { useLayoutEffect, useRef, useState, type CSSProperties, type ReactNode } from 'react';
import type { DocumentStyleDefinition } from '../../api/models/documents';
import { pageMetrics } from '../../documents/pageLayout';
import { clearPageSpacers, paginateEditor } from './paginateEditor';
import styles from './PagedDocument.module.css';

export function PagedDocument({ children, definition }: { children: ReactNode; definition?: DocumentStyleDefinition }) {
  const flow = useRef<HTMLDivElement>(null);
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
    const mutations = new MutationObserver(() => schedule());
    const watch = () => mutations.observe(node, { subtree: true, childList: true, characterData: true, attributes: true });
    const measure = () => {
      if (cancelled || composing) return;
      mutations.disconnect();
      setPages(paginateEditor(node, bodyHeight, stride));
      watch();
    };
    const schedule = () => { cancelAnimationFrame(frame); frame = requestAnimationFrame(measure); };
    const beforeInput = () => { if (!composing) clearPageSpacers(node); };
    const beginComposition = () => { clearPageSpacers(node); composing = true; };
    const endComposition = () => { composing = false; schedule(); };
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
    <div className={styles.count}>Страниц: {pages}</div>
    <div className={styles.viewport}>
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
