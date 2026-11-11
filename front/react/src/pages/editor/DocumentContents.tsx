import type { CSSProperties } from 'react';
import type { DemoStyle, DocumentBlock } from '../../demo/types';
import { usePageNumbers } from './pageNumbers';

interface DocumentContentsProps {
  blocks: DocumentBlock[];
  numbers: Map<string, string>;
  settings?: DemoStyle['tableOfContents'] & { includePageNumbers?: boolean; useDotLeader?: boolean };
  documentStyle: DemoStyle;
}

function isIncludedHeading(block: DocumentBlock, settings: DocumentContentsProps['settings']) {
  if (block.type === 'structural-heading') {
    const isContentsTitle = ['СОДЕРЖАНИЕ', 'ОГЛАВЛЕНИЕ'].includes(block.text.trim().toLocaleUpperCase('ru'));
    return (settings?.includeStructuralHeadings ?? true) && !isContentsTitle;
  }

  if (!block.type.startsWith('heading-')) return false;
  const level = Number(block.type.slice(-1));
  return level >= (settings?.minimumHeadingLevel ?? 1) && level <= (settings?.maximumHeadingLevel ?? 4);
}

const ENTRY: CSSProperties = { display: 'flex', alignItems: 'baseline', gap: '0.4em' };
const LINK: CSSProperties = { color: 'inherit', textDecoration: 'none', cursor: 'pointer' };

/**
 * Содержание по ГОСТ: строки — шрифтом документа, без цвета ссылки; номер раздела, название (в регистре,
 * который задаёт стиль заголовка) и номер страницы у правого края. Отточие — если включено в стиле.
 */
export function DocumentContents({ blocks, numbers, settings, documentStyle }: DocumentContentsProps) {
  const pages = usePageNumbers();
  const headings = blocks.filter((block) => isIncludedHeading(block, settings));
  const showPages = settings?.includePageNumbers ?? true;
  const dots = settings?.useDotLeader ?? false;
  return (
    <nav aria-label="Автоматическое оглавление">
      {headings.map((heading) => {
        const uppercase = documentStyle.elements[heading.type]?.uppercase;
        const number = numbers.get(heading.id);
        return (
          <div key={heading.id} style={ENTRY}>
            <a
              href={`#block-${heading.id}`}
              style={{ ...LINK, textTransform: uppercase ? 'uppercase' : 'none' }}
              onClick={(event) => {
                event.preventDefault();
                document.getElementById(`block-${heading.id}`)?.scrollIntoView({ block: 'center', behavior: 'smooth' });
              }}
            >
              {number ? `${number} ` : ''}{heading.text}
            </a>
            {showPages && (
              <>
                <span aria-hidden="true" style={{ flex: 1, minWidth: '1em', borderBottom: dots ? '1px dotted currentColor' : 0 }} />
                <span>{pages.get(heading.id) ?? ''}</span>
              </>
            )}
          </div>
        );
      })}
    </nav>
  );
}
