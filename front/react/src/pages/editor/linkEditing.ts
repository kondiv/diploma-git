import type { ServerBlock } from '../../api/documents';
import type { DocumentBlock } from '../../demo/types';
import { toServerContent } from '../../documents/contentMapping';

type TextRun = NonNullable<ServerBlock['runs']>[number];

export function isSupportedLink(link: string): boolean {
  try {
    return ['http:', 'https:', 'mailto:'].includes(new URL(link).protocol);
  } catch {
    return /^#[A-Za-z_][A-Za-z0-9_]{0,39}$/.test(link);
  }
}

export function replaceBlockLink(block: DocumentBlock, start: number, length: number, link: string | null): DocumentBlock {
  const source = toServerContent([block]).blocks[0];
  const input = source.runs ?? [{ text: source.text, link: null }];
  const output: TextRun[] = [];
  const end = start + length;
  let offset = 0;

  for (const run of input) {
    output.push(...sliceRun(run, 0, Math.max(0, start - offset), run.link));
    output.push(...sliceRun(run, Math.max(0, start - offset), Math.min(run.text.length, end - offset), link));
    output.push(...sliceRun(run, Math.max(0, end - offset), run.text.length, run.link));
    offset += run.text.length;
  }

  return { ...block, source: { ...source, runs: output } };
}

function sliceRun(run: TextRun, start: number, end: number, link: TextRun['link']): TextRun[] {
  const text = run.text.slice(Math.min(run.text.length, start), Math.min(run.text.length, end));
  return end > start && text ? [{ ...run, text, link }] : [];
}
