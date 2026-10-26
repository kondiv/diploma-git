// Читает и отображает оформление отдельных фрагментов текста редактора.
import type { ServerBlock } from '../../api/documents';

type Runs = NonNullable<ServerBlock['runs']>;

/** Read only supported inline data; pasted HTML and computed profile fonts are not persisted. */
export function readInlineRuns(element: HTMLElement): Runs {
  const runs: Runs = [];
  const walker = document.createTreeWalker(element, NodeFilter.SHOW_TEXT);
  let node = walker.nextNode();
  while (node) {
    const text = node.textContent ?? '';
    let bold: boolean | null = null;
    let link: string | null = null;
    let imported: Pick<Runs[number], 'formatting' | 'sourceRunId'> = {};
    for (let parent = node.parentElement; parent && parent !== element; parent = parent.parentElement) {
      if (bold === null) {
        const weight = parent.style.fontWeight;
        if (parent.dataset.bold) bold = parent.dataset.bold === 'true';
        else if (weight === 'normal' || weight === '400') bold = false;
        else if (weight === 'bold' || Number(weight) >= 600 || ['B', 'STRONG'].includes(parent.tagName))
          bold = true;
      }
      if (parent.dataset.docxRun && !imported.formatting) {
        try {
          imported = JSON.parse(parent.dataset.docxRun);
        } catch {
          /* Ignore incomplete DOM metadata. */
        }
      }
      if (parent.tagName === 'A') {
        const href = parent.getAttribute('href');
        if (href && /^(https?:|mailto:|#)/i.test(href)) link = href;
      }
    }
    const previous = runs.at(-1);
    if (
      previous &&
      previous.bold === bold &&
      previous.link === link &&
      JSON.stringify({ formatting: previous.formatting, sourceRunId: previous.sourceRunId }) ===
        JSON.stringify(imported)
    )
      previous.text += text;
    else if (text) runs.push({ text, bold, link, ...imported });
    node = walker.nextNode();
  }
  return runs;
}

export function inlineNodes(runs: Runs): Node[] {
  return runs.map((run) => {
    let node: Node = document.createTextNode(run.text);
    if (run.formatting) {
      const span = document.createElement('span');
      span.dataset.docxRun = JSON.stringify({ formatting: run.formatting, sourceRunId: run.sourceRunId });
      const format = run.formatting;
      Object.assign(span.style, {
        fontFamily: format.fontFamily,
        fontSize: `${format.fontSizePt}pt`,
        color: format.color,
        fontStyle: format.italic ? 'italic' : 'normal',
        textDecoration:
          [format.underline ? 'underline' : '', format.strikeThrough ? 'line-through' : '']
            .filter(Boolean)
            .join(' ') || 'none',
        letterSpacing: `${format.characterSpacingPt}pt`,
        fontVariant: format.smallCaps ? 'small-caps' : 'normal',
      });
      span.append(node);
      node = span;
    }
    if (run.bold != null) {
      const span = document.createElement('span');
      span.dataset.bold = String(run.bold);
      span.style.fontWeight = run.bold ? '700' : '400';
      span.append(node);
      node = span;
    }
    if (run.link && /^(https?:|mailto:|#)/i.test(run.link)) {
      const link = document.createElement('a');
      link.href = run.link;
      link.rel = 'noopener noreferrer';
      if (!run.link.startsWith('#')) link.target = '_blank';
      link.append(node);
      node = link;
    }
    return node;
  });
}
