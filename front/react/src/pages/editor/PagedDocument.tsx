// Показывает страницы по серверной карте; браузер не измеряет строки и не выбирает переносы.
import { useLayoutEffect, useRef, useState, type CSSProperties, type ReactNode } from 'react';
import type { DocumentStyleDefinition } from '../../api/models/documents';
import type { DocumentBlock } from '../../demo/types';
import { pageMetrics } from '../../documents/pageLayout';
import { applyServerLayout, placePendingBlocks } from './serverLayoutDom';
import { useServerDocumentLayout } from './useServerDocumentLayout';
import styles from './PagedDocument.module.css';

interface PagedDocumentProps {
  documentId: string;
  blocks: DocumentBlock[];
  readOnly: boolean;
  definition?: DocumentStyleDefinition;
  children: ReactNode;
}

export function PagedDocument({ documentId, blocks, readOnly, definition, children }: PagedDocumentProps) {
  const flow = useRef<HTMLDivElement>(null);
  const composing = useRef(false);
  const [compositionVersion, setCompositionVersion] = useState(0);
  const server = useServerDocumentLayout(documentId, blocks, readOnly, definition);
  const layout = server.result?.layout;
  const metrics = layout
    ? {
        width: layout.pageWidthMm,
        height: layout.pageHeightMm,
        left: layout.marginLeftMm,
        right: layout.marginRightMm,
        top: layout.marginTopMm,
      }
    : pageMetrics(definition);
  const gap = 24;
  const pxPerMm = 96 / 25.4;
  const stride = metrics.height * pxPerMm + gap;

  useLayoutEffect(() => {
    if (!flow.current || !server.result || composing.current) return;
    if (server.result.source === blocks) {
      applyServerLayout(flow.current, blocks, server.result.layout);
    } else {
      placePendingBlocks(flow.current, blocks, server.result.source, server.result.layout);
    }
  }, [server.result, blocks, compositionVersion]);

  const variables = {
    '--page-width': `${metrics.width}mm`,
    '--page-height': `${metrics.height}mm`,
    '--content-width': `${metrics.width - metrics.left - metrics.right}mm`,
    '--left': `${metrics.left}mm`,
    '--top': `${layout ? 0 : metrics.top}mm`,
  } as CSSProperties;
  const numbering = definition?.layout.pageNumbering;
  const pageCount = layout?.pageCount ?? 0;

  return (
    <section className={styles.container} style={variables} aria-label="Серверные страницы документа">
      <div className={styles.count} aria-live="polite">
        {layout ? `Страниц: ${pageCount}` : 'Сервер рассчитывает страницы…'}
        {layout && server.pending && ' · Пересчёт на сервере…'}
        {server.error && (
          <span role="alert">
            {' '}
            {server.error} Размещение последних правок не подтверждено.{' '}
            <button type="button" onClick={server.retry}>
              Повторить
            </button>
          </span>
        )}
      </div>
      {layout && layout.warnings.length > 0 && (
        <details className={styles.warnings}>
          <summary>Особенности серверного расчёта</summary>
          <ul>
            {layout.warnings.map((warning) => (
              <li key={warning}>{warning}</li>
            ))}
          </ul>
        </details>
      )}
      <div className={styles.viewport}>
        <div className={styles.strip} style={{ minHeight: pageCount ? pageCount * stride - gap : 300 }}>
          {Array.from({ length: pageCount }, (_, index) => {
            const physical = index + 1;
            const first = Number(numbering?.firstNumberedPage ?? 1);
            const show =
              Boolean(numbering?.enabled) &&
              physical >= first &&
              (physical > 1 || Boolean(numbering?.showOnFirstPage));
            return (
              <div key={index} className={styles.sheet} style={{ top: index * stride }} aria-hidden="true">
                {index < pageCount - 1 && <span className={styles.pageGap} style={{ height: gap }} />}
                <span className={styles.pageLabel}>Страница {physical}</span>
                {show && (
                  <span className={styles.number}>
                    {String(numbering?.prefix ?? '')}
                    {physical - first + Number(numbering?.startAt ?? 1)}
                    {String(numbering?.suffix ?? '')}
                  </span>
                )}
              </div>
            );
          })}
          <div
            ref={flow}
            data-server-pages=""
            className={styles.flow}
            onCompositionStartCapture={() => {
              composing.current = true;
            }}
            onCompositionEndCapture={() => {
              composing.current = false;
              setCompositionVersion((version) => version + 1);
            }}
          >
            {children}
          </div>
        </div>
      </div>
    </section>
  );
}
