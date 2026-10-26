// Отображает изображение документа и элементы его настройки.
import type { ServerBlock } from '../../api/models/documents';
import type { DocumentObjectEditorProps } from './DocumentObjectEditorProps';

const clampDimension = (value: number) => Math.max(1, Math.min(500, value));

export function DocumentImageEditor({ block, readOnly, onChange }: DocumentObjectEditorProps) {
  const image = block.source?.image;
  if (!image) return null;

  const updateImage = (changes: Partial<NonNullable<ServerBlock['image']>>) =>
    onChange({
      ...block,
      source: { ...block.source!, image: { ...image, ...changes } },
    });

  const resizeImage = (value: string) => {
    const width = clampDimension(Number(value));
    const height = clampDimension((image.heightMm * width) / image.widthMm);
    updateImage({ widthMm: width, heightMm: height });
  };

  return (
    <figure style={{ margin: 0 }}>
      <img
        src={`data:${image.contentType};base64,${image.dataBase64}`}
        alt={image.altText}
        style={{
          width: `${image.widthMm}mm`,
          maxWidth: '100%',
          height: 'auto',
          aspectRatio: `${image.widthMm} / ${image.heightMm}`,
          display: 'block',
          margin: '0 auto',
        }}
      />
      {!readOnly && (
        <figcaption data-editor-ui>
          <label>
            Описание
            <input
              value={image.altText}
              maxLength={1000}
              onChange={(event) => updateImage({ altText: event.target.value })}
            />
          </label>{' '}
          <label>
            Ширина, мм
            <input
              type="number"
              min={1}
              max={500}
              value={image.widthMm}
              onChange={(event) => resizeImage(event.target.value)}
            />
          </label>
        </figcaption>
      )}
    </figure>
  );
}
