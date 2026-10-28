// Применяет готовые серверные координаты; не измеряет DOM и не определяет границы страниц.
import type { DocumentLayout, DocumentLineLayout } from '../../api/models/documentLayout';
import type { DocumentBlock } from '../../demo/types';
import { scrollCaretIntoView } from './caret';

const PX_PER_MM = 96 / 25.4;
const PAGE_GAP_PX = 24;

function textPoint(element: HTMLElement, offset: number): [Node, number] {
  const lastLine = element.lastElementChild;
  if (
    offset === (element.textContent ?? '').length &&
    lastLine instanceof HTMLElement &&
    lastLine.dataset.serverLine !== undefined &&
    !lastLine.textContent
  ) {
    return [lastLine, 0];
  }
  const walker = document.createTreeWalker(element, NodeFilter.SHOW_TEXT);
  for (let node = walker.nextNode(); node; node = walker.nextNode()) {
    const length = node.textContent?.length ?? 0;
    if (offset <= length) {
      return [node, offset];
    }
    offset -= length;
  }
  return [element, element.childNodes.length];
}

function preserveSelection(flow: HTMLElement) {
  const selection = window.getSelection();
  if (!selection?.anchorNode || !selection.focusNode) return () => {};
  const capture = (node: Node, offset: number) => {
    const parent = node instanceof Element ? node : node.parentElement;
    const element = parent?.closest<HTMLElement>('[contenteditable="true"]');
    if (!element || !flow.contains(element)) return null;
    const range = document.createRange();
    range.selectNodeContents(element);
    range.setEnd(node, offset);
    return { element, offset: range.toString().length };
  };
  const anchor = capture(selection.anchorNode, selection.anchorOffset);
  const focus = capture(selection.focusNode, selection.focusOffset);
  return () => {
    if (anchor && focus) {
      selection.setBaseAndExtent(
        ...textPoint(anchor.element, anchor.offset),
        ...textPoint(focus.element, focus.offset),
      );
    }
  };
}

function globalTop(line: { pageIndex: number; topMm: number }, pageHeightMm: number) {
  return line.pageIndex * (pageHeightMm * PX_PER_MM + PAGE_GAP_PX) + line.topMm * PX_PER_MM;
}

function applyTextLines(element: HTMLElement, lines: DocumentLineLayout[], pageHeightMm: number) {
  element.querySelectorAll('[data-server-empty-line]').forEach((line) => line.remove());
  element.querySelectorAll('[data-server-line]').forEach((line) => line.replaceWith(...line.childNodes));
  element.normalize();
  if (
    lines.length === 0 ||
    (element.textContent ?? '').length !== lines.reduce((sum, line) => sum + line.length, 0)
  ) {
    return;
  }

  const rendered: HTMLElement[] = [];
  for (let index = lines.length - 1; index >= 0; index--) {
    const line = lines[index];
    const range = document.createRange();
    range.setStart(...textPoint(element, line.offset));
    range.setEnd(...textPoint(element, line.offset + line.length));
    const span = document.createElement('span');
    span.dataset.serverLine = '';
    span.append(range.extractContents());
    if (line.length === 0) {
      const empty = document.createElement('br');
      empty.dataset.serverEmptyLine = '';
      span.append(empty);
    }
    const next = lines[index + 1];
    const height = next
      ? globalTop(next, pageHeightMm) - globalTop(line, pageHeightMm)
      : line.heightMm * PX_PER_MM;
    Object.assign(span.style, {
      display: 'block',
      height: `${height}px`,
      lineHeight: `${line.heightMm}mm`,
      whiteSpace: 'pre',
      textIndent: index === 0 ? 'inherit' : '0',
    });
    rendered.unshift(span);
  }
  element.replaceChildren(...rendered);
}

// До ответа сервера новый блок остаётся рядом с последней подтверждённой позицией ввода.
// Это временная координата, а не расчёт новой страницы или новых строк в браузере.
export function placePendingBlocks(
  flow: HTMLElement,
  blocks: DocumentBlock[],
  previousBlocks: DocumentBlock[],
  layout: DocumentLayout,
) {
  const plans = new Map(layout.blocks.map((plan) => [previousBlocks[plan.blockIndex]?.id, plan]));
  let anchor = layout.marginTopMm * PX_PER_MM;
  for (const block of blocks) {
    const plan = plans.get(block.id);
    if (plan) {
      const lastLine = plan.lines.at(-1);
      const lastRow = plan.rows.at(-1);
      anchor = lastLine
        ? globalTop(lastLine, layout.pageHeightMm) + lastLine.heightMm * PX_PER_MM
        : lastRow
          ? globalTop(lastRow, layout.pageHeightMm) +
            lastRow.heightMm * PX_PER_MM +
            (lastRow.endPageIndex - lastRow.pageIndex) * PAGE_GAP_PX
          : globalTop(plan, layout.pageHeightMm) + plan.heightMm * PX_PER_MM;
      continue;
    }

    const element = flow.querySelector<HTMLElement>(`#block-${CSS.escape(block.id)}`);
    if (!element) continue;
    element.dataset.serverPendingBlock = '';
    element.style.setProperty('--server-top', `${anchor}px`);
    element.style.setProperty(
      '--server-width',
      `${layout.pageWidthMm - layout.marginLeftMm - layout.marginRightMm}mm`,
    );
  }
  flow.dispatchEvent(new Event('server-document-pending-layout'));
}

export function applyServerLayout(flow: HTMLElement, blocks: DocumentBlock[], layout: DocumentLayout) {
  const restore = preserveSelection(flow);
  const scrollPositions: Array<{ element: HTMLElement; top: number; left: number }> = [];
  if (flow.contains(document.activeElement)) {
    for (let element = flow.parentElement; element; element = element.parentElement) {
      scrollPositions.push({ element, top: element.scrollTop, left: element.scrollLeft });
    }
  }
  flow.querySelectorAll<HTMLElement>('[data-server-layout-block]').forEach((element) => {
    delete element.dataset.serverLayoutBlock;
  });
  flow.querySelectorAll('[data-server-row-gap]').forEach((element) => element.remove());

  for (const plan of layout.blocks) {
    const block = blocks[plan.blockIndex];
    const element = block && flow.querySelector<HTMLElement>(`#block-${CSS.escape(block.id)}`);
    if (!element) continue;

    delete element.dataset.serverPendingBlock;
    element.dataset.serverLayoutBlock = '';
    element.style.setProperty('--server-top', `${globalTop(plan, layout.pageHeightMm)}px`);
    const blockWidth =
      plan.rows.length > 0 ? layout.pageWidthMm - layout.marginLeftMm - layout.marginRightMm : plan.widthMm;
    element.style.setProperty('--server-width', `${blockWidth}mm`);
    if (!element.dataset.documentObject) {
      applyTextLines(element, plan.lines, layout.pageHeightMm);
      const firstLine = element.querySelector<HTMLElement>('[data-server-line]');
      if (firstLine && plan.marker !== null) firstLine.dataset.serverNumber = plan.marker.trimEnd();
      if (firstLine && !element.textContent) {
        firstLine.dataset.serverPlaceholder = element.dataset.placeholder ?? '';
      }
    }
    const image = element.querySelector<HTMLImageElement>('img');
    if (image && plan.objectWidthMm > 0) {
      image.style.width = `${plan.objectWidthMm}mm`;
      image.style.height = `${plan.objectHeightMm}mm`;
    }

    if (plan.rows.length > 0) {
      const table = element.querySelector('table');
      if (table) table.style.width = `${plan.widthMm}mm`;
      const rows = [...element.querySelectorAll<HTMLTableRowElement>('tbody > tr')];
      for (let index = 0; index < plan.rows.length; index++) {
        const rowPlan = plan.rows[index];
        const row = rows[rowPlan.rowIndex];
        if (!row) continue;
        row.style.height = `${rowPlan.heightMm * PX_PER_MM + (rowPlan.endPageIndex - rowPlan.pageIndex) * PAGE_GAP_PX}px`;
        for (const cell of rowPlan.cells) {
          const input = row.querySelector<HTMLElement>(`[data-table-cell="${cell.columnIndex}"]`);
          if (input) applyTextLines(input, cell.lines, layout.pageHeightMm);
        }
        const previous = plan.rows[index - 1];
        if (previous && previous.endPageIndex !== rowPlan.pageIndex) {
          const gap = document.createElement('tr');
          gap.dataset.serverRowGap = '';
          gap.setAttribute('aria-hidden', 'true');
          const cell = gap.insertCell();
          cell.colSpan = row.cells.length;
          const distance =
            globalTop(rowPlan, layout.pageHeightMm) -
            globalTop(previous, layout.pageHeightMm) -
            previous.heightMm * PX_PER_MM -
            (previous.endPageIndex - previous.pageIndex) * PAGE_GAP_PX;
          cell.style.cssText = `height:${Math.max(0, distance)}px;padding:0;border:0`;
          row.before(gap);
          if (rowPlan.repeatedHeaderTopMm !== null && rows[0]) {
            const header = rows[0].cloneNode(true) as HTMLTableRowElement;
            header.dataset.serverRowGap = '';
            header.setAttribute('aria-hidden', 'true');
            header.querySelectorAll<HTMLElement>('[contenteditable]').forEach((cell) => {
              cell.contentEditable = 'false';
              cell.tabIndex = -1;
            });
            cell.style.height = `${Math.max(0, distance - layout.blocks[plan.blockIndex].rows[0].heightMm * PX_PER_MM)}px`;
            row.before(header);
          }
        }
      }
    }
  }
  restore();
  for (const { element, top, left } of scrollPositions) {
    element.scrollTop = top;
    element.scrollLeft = left;
  }
  const active = document.activeElement;
  if (active instanceof HTMLElement && flow.contains(active) && window.getSelection()?.isCollapsed) {
    scrollCaretIntoView(active);
  }
  flow.dispatchEvent(new Event('server-document-layout'));
}
