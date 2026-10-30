/** Ошибка чтения файла, понятная пользователю. */
export class DocxImportError extends Error {}

interface ZipEntry {
  method: number;
  data: Uint8Array<ArrayBuffer>;
}

/** Содержимое архива: записи распаковываются по требованию, чтобы не держать в памяти лишнее. */
export interface ZipArchive {
  has: (name: string) => boolean;
  bytes: (name: string) => Promise<Uint8Array<ArrayBuffer> | null>;
  text: (name: string) => Promise<string | null>;
}

const END_OF_CENTRAL_DIRECTORY = 0x06054b50;
const CENTRAL_FILE_HEADER = 0x02014b50;
const LOCAL_FILE_HEADER = 0x04034b50;

/**
 * Минимальное чтение ZIP для DOCX без сторонних библиотек: записи «stored» и «deflate»,
 * распаковка — встроенным `DecompressionStream`. ZIP64 и шифрование не поддерживаются.
 */
export function readZip(buffer: ArrayBuffer): ZipArchive {
  const view = new DataView(buffer);
  const bytes = new Uint8Array(buffer);
  let end = -1;
  for (let index = bytes.length - 22; index >= Math.max(0, bytes.length - 22 - 0xffff); index--) {
    if (view.getUint32(index, true) === END_OF_CENTRAL_DIRECTORY) {
      end = index;
      break;
    }
  }
  if (end < 0) throw new DocxImportError('Файл повреждён или это не документ Word (.docx).');

  const entries = new Map<string, ZipEntry>();
  const decoder = new TextDecoder();
  const count = view.getUint16(end + 10, true);
  let offset = view.getUint32(end + 16, true);
  for (let index = 0; index < count; index++) {
    if (view.getUint32(offset, true) !== CENTRAL_FILE_HEADER) {
      throw new DocxImportError('Файл повреждён: не удалось прочитать оглавление архива.');
    }
    const method = view.getUint16(offset + 10, true);
    const compressedSize = view.getUint32(offset + 20, true);
    const nameLength = view.getUint16(offset + 28, true);
    const extraLength = view.getUint16(offset + 30, true);
    const commentLength = view.getUint16(offset + 32, true);
    const localOffset = view.getUint32(offset + 42, true);
    const name = decoder.decode(bytes.subarray(offset + 46, offset + 46 + nameLength));
    offset += 46 + nameLength + extraLength + commentLength;

    if (view.getUint32(localOffset, true) !== LOCAL_FILE_HEADER) continue;
    const start =
      localOffset + 30 + view.getUint16(localOffset + 26, true) + view.getUint16(localOffset + 28, true);
    entries.set(name, { method, data: bytes.slice(start, start + compressedSize) });
  }

  const read = async (name: string) => {
    const entry = entries.get(name);
    if (!entry) return null;
    if (entry.method === 0) return entry.data;
    if (entry.method !== 8) throw new DocxImportError('Файл сжат неподдерживаемым способом.');
    const stream = new Blob([entry.data]).stream().pipeThrough(new DecompressionStream('deflate-raw'));
    return new Uint8Array(await new Response(stream).arrayBuffer());
  };

  return {
    has: (name) => entries.has(name),
    bytes: read,
    text: async (name) => {
      const data = await read(name);
      return data ? new TextDecoder().decode(data) : null;
    },
  };
}
