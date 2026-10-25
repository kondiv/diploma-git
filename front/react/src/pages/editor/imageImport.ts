import type { ServerBlock } from '../../api/documents';

export async function readImageBlock(file: File): Promise<ServerBlock> {
  const dataUrl = await readFileDataUrl(file);
  const image = await loadImage(dataUrl);
  const widthMm = Math.min(120, 120 * image.naturalWidth / image.naturalHeight);
  const heightMm = widthMm * image.naturalHeight / image.naturalWidth;

  return {
    type: 'Image',
    text: '',
    image: {
      dataBase64: dataUrl.split(',')[1],
      contentType: file.type,
      altText: file.name,
      widthMm: Math.max(1, widthMm),
      heightMm: Math.max(1, heightMm),
    },
  };
}

function readFileDataUrl(file: File): Promise<string> {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(String(reader.result));
    reader.onerror = reject;
    reader.readAsDataURL(file);
  });
}

function loadImage(dataUrl: string): Promise<HTMLImageElement> {
  return new Promise((resolve, reject) => {
    const image = new Image();
    image.onload = () => resolve(image);
    image.onerror = reject;
    image.src = dataUrl;
  });
}
