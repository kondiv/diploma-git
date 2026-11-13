import type { ServerBlock, ParagraphStyleDefinition } from '../api/documents';

export type InlineRun = NonNullable<ServerBlock['runs']>[number] & {
  formatting?: ParagraphStyleDefinition | null;
  sourceRunId?: number | null;
};

export function inlineText(runs: InlineRun[]): string {
  return runs.map(run => run.text).join('');
}

export function inlineRuns(block: ServerBlock): InlineRun[] {
  if (block.runs?.length) return block.runs.map(run => ({ ...run }));
  return [{ text: block.text, link: null, formatting: (block as ServerBlock & { formatting?: ParagraphStyleDefinition }).formatting }];
}

export function sliceInline(runs: InlineRun[], start: number, end: number): InlineRun[] {
  let offset = 0;
  const result: InlineRun[] = [];
  for (const run of runs) {
    const from = Math.max(0, start - offset);
    const to = Math.min(run.text.length, end - offset);
    if (to > from) result.push({ ...run, text: run.text.slice(from, to) });
    offset += run.text.length;
  }
  return result;
}

export function replaceInline(runs: InlineRun[], start: number, end: number, text: string, bold?: boolean): InlineRun[] {
  const before = sliceInline(runs, 0, start);
  const after = sliceInline(runs, end, inlineText(runs).length);
  let inherited = before.at(-1) ?? after[0] ?? runs[0] ?? { text: '', link: null };
  if (inherited.link?.startsWith('#source_') && after[0]?.link !== inherited.link) inherited = { ...inherited, link: null };
  if (bold != null) inherited = { ...inherited, bold };
  const middle = text ? [{ ...inherited, text }] : [];
  const result = [...before, ...middle, ...after];
  return result.length ? result : [{ ...inherited, text: '' }];
}

export function formatInline(runs: InlineRun[], start: number, end: number, changes: Partial<InlineRun>): InlineRun[] {
  return [...sliceInline(runs, 0, start),
    ...sliceInline(runs, start, end).map(run => ({ ...run, ...changes })),
    ...sliceInline(runs, end, inlineText(runs).length)];
}

export function supportedLink(link: string | null): boolean {
  if (link === null) return true;
  if (/^#[A-Za-z_][A-Za-z0-9_]*$/.test(link)) return true;
  try { return ['http:', 'https:', 'mailto:'].includes(new URL(link).protocol); }
  catch { return false; }
}

export function deletionRange(text: string, start: number, end: number, backwards: boolean): [number, number] {
  if (start !== end) return [start, end];
  const boundaries = Array.from(new Intl.Segmenter(undefined, { granularity: 'grapheme' }).segment(text), part => part.index);
  if (backwards) return [boundaries.findLast(offset => offset < start) ?? 0, end];
  return [start, boundaries.find(offset => offset > end) ?? text.length];
}
