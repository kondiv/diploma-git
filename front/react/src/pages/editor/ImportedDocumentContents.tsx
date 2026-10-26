// Показывает исходное оглавление DOCX и переходы к заголовкам документа.
import { useLayoutEffect, useRef, type MouseEvent } from 'react';
import type { ImportedContentsEntry } from '../../api/models/documents';
import type { DemoStyle, DocumentBlock } from '../../demo/types';
import { elementCss } from '../../demo/styleCss';
import { formatFromServer } from '../../documents/styleMapping';
import { inlineNodes } from './inlineFormatting';

function ContentsLabel({ entry }: { entry: ImportedContentsEntry }) {
  const ref = useRef<HTMLSpanElement>(null);

  useLayoutEffect(() => {
    ref.current?.replaceChildren(...inlineNodes(entry.runs));
  }, [entry]);
  return <span ref={ref} />;
}

interface ImportedDocumentContentsProps {
  entries: ImportedContentsEntry[];
  blocks: DocumentBlock[];
  documentStyle: DemoStyle;
}

export function ImportedDocumentContents({ entries, blocks, documentStyle }: ImportedDocumentContentsProps) {
  const handleMouseDown = (event: MouseEvent<HTMLElement>) => {
    // Сохраняем фокус до перехода к заголовку, чтобы панель объекта не пересчитала промежутки страниц.
    if ((event.target as HTMLElement).closest('a')) {
      event.preventDefault();
    }
  };

  const handleContentsClick = (event: MouseEvent<HTMLElement>) => {
    const href = (event.target as HTMLElement).closest('a')?.getAttribute('href');
    if (!href?.startsWith('#')) {
      return;
    }

    const bookmark = href.slice(1);
    const target = blocks.find((block) => block.source?.sourceBookmarks?.includes(bookmark));
    if (target) {
      event.preventDefault();
      requestAnimationFrame(() => {
        const headingElement = document.getElementById('block-' + target.id);
        headingElement?.scrollIntoView({ block: 'start' });
      });
    }
  };

  return (
    <nav aria-label="Содержание исходного DOCX" onMouseDown={handleMouseDown} onClick={handleContentsClick}>
      {entries.map((entry, index) => {
        const format = formatFromServer(entry.formatting, documentStyle.elements.body);
        const width = entry.tabPositionMm
          ? `${entry.tabPositionMm - entry.formatting.leftIndentMm}mm`
          : undefined;

        return (
          <div
            key={index}
            style={{
              ...elementCss(format),
              display: 'flex',
              alignItems: 'baseline',
              textIndent: 0,
              maxWidth: '100%',
              width,
            }}
          >
            <span
              style={{
                minWidth: 0,
                paddingLeft: `${Math.max(0, entry.formatting.firstLineIndentMm)}mm`,
              }}
            >
              <ContentsLabel entry={entry} />
            </span>
            {entry.pageNumber !== null && (
              <>
                <span
                  aria-hidden="true"
                  style={{
                    flex: '1 0 1em',
                    borderBottom: entry.dottedLeader ? '1px dotted currentColor' : undefined,
                    margin: '0 3px',
                  }}
                />
                <span style={{ flexShrink: 0 }}>{entry.pageNumber}</span>
              </>
            )}
          </div>
        );
      })}
    </nav>
  );
}
