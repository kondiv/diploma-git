import type { DemoStyle, DocumentBlock } from '../../demo/types';

interface DocumentContentsProps {
  blocks: DocumentBlock[];
  numbers: Map<string, string>;
  settings?: DemoStyle['tableOfContents'];
}

function isIncludedHeading(block: DocumentBlock, settings: DemoStyle['tableOfContents']) {
  if (block.type === 'structural-heading') {
    const isContentsTitle = ['СОДЕРЖАНИЕ', 'ОГЛАВЛЕНИЕ'].includes(block.text.trim().toLocaleUpperCase('ru'));
    return (settings?.includeStructuralHeadings ?? true) && !isContentsTitle;
  }

  if (!block.type.startsWith('heading-')) return false;
  const level = Number(block.type.slice(-1));
  return level >= (settings?.minimumHeadingLevel ?? 1) && level <= (settings?.maximumHeadingLevel ?? 4);
}

export function DocumentContents({ blocks, numbers, settings }: DocumentContentsProps) {
  const headings = blocks.filter((block) => isIncludedHeading(block, settings));
  return (
    <nav aria-label="Автоматическое оглавление">
      {headings.map((heading) => {
        const indent = heading.type === 'structural-heading' ? 0 : (Number(heading.type.slice(-1)) - 1) * 12;
        return (
          <div key={heading.id} style={{ paddingLeft: indent }}>
            <a href={`#block-${heading.id}`}>{numbers.get(heading.id)} {heading.text}</a>
          </div>
        );
      })}
    </nav>
  );
}
