import type { DemoStyle, DocumentBlock } from '../../demo/types';
import type { CSSProperties } from 'react';

export interface DocumentObjectEditorProps {
  block: DocumentBlock;
  documentStyle: DemoStyle;
  readOnly: boolean;
  onChange: (block: DocumentBlock) => void;
}

export interface DocumentObjectProps extends DocumentObjectEditorProps {
  blocks: DocumentBlock[];
  numbers: Map<string, string>;
  onRemove: () => void;
  onFocus: () => void;
  css: CSSProperties;
  toc?: DemoStyle['tableOfContents'];
}
