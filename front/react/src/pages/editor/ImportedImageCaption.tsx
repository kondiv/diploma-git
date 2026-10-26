// Показывает подпись изображения с оформлением из исходного DOCX.
import { useLayoutEffect, useRef } from 'react';
import type { ServerBlock } from '../../api/models/documents';
import type { DemoStyle } from '../../demo/types';
import { elementCss } from '../../demo/styleCss';
import { formatFromServer } from '../../documents/styleMapping';
import { inlineNodes } from './inlineFormatting';

interface ImportedImageCaptionProps {
  caption: NonNullable<ServerBlock['importedImageCaption']>;
  documentStyle: DemoStyle;
}

export function ImportedImageCaption({ caption, documentStyle }: ImportedImageCaptionProps) {
  const text = useRef<HTMLDivElement>(null);

  useLayoutEffect(() => {
    text.current?.replaceChildren(...inlineNodes(caption.runs));
  }, [caption]);

  const captionFormat = formatFromServer(caption.formatting, documentStyle.elements.body);

  return (
    <div
      ref={text}
      data-imported-image-caption
      style={{
        ...elementCss(captionFormat),
        whiteSpace: 'pre-wrap',
      }}
    />
  );
}
