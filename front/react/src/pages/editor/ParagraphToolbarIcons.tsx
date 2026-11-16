import type { TextAlignment } from '../../api/documents';

export function ParagraphAlignmentIcon({ alignment }: { alignment: TextAlignment }) {
  const start = alignment === 'Center' ? 6 : alignment === 'Right' ? 10 : 3;
  return (
    <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor"
      strokeWidth="1.8" strokeLinecap="round" aria-hidden="true">
      <path d="M3 5h18M3 13h18" />
      <path d={`M${start} 9h${alignment === 'Justify' ? 18 : 11}M${start} 17h${alignment === 'Justify' ? 18 : 11}`} />
    </svg>
  );
}

export function ListIndentIcon({ direction }: { direction: 'indent' | 'outdent' }) {
  return (
    <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor"
      strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      <path d="M3 4h18M10 9h11M10 14h11M3 20h18" />
      <path d={direction === 'indent' ? 'M2 9l4 3-4 3' : 'M6 9l-4 3 4 3'} />
    </svg>
  );
}
