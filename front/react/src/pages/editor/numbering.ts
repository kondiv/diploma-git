// Рассчитывает отображаемые номера заголовков, списков и объектов документа.
import type { DemoStyle, DocumentBlock } from '../../demo/types';

/** Структурные элементы ГОСТ 7.32-2017 не нумеруются: введение, заключение, содержание, источники. */
const STRUCTURAL_HEADINGS = [
  'введение',
  'заключение',
  'содержание',
  'список использованных источников',
  'список источников',
];

export function isStructuralHeading(block: DocumentBlock) {
  return (
    block.type === 'structural-heading' ||
    (block.type === 'heading-1' && STRUCTURAL_HEADINGS.includes(block.text.trim().toLocaleLowerCase('ru')))
  );
}

/**
 * Номера блоков формирует система по стилю, а не ручной текст:
 * разделы «1.», «1.1.», «1.1.1.»; нумерованный список «1.» в пределах одного перечисления;
 * источники «1.» сквозной нумерацией; подписи «Рисунок N —».
 */
export function computeNumbers(blocks: DocumentBlock[], style: DemoStyle): Map<string, string> {
  const numbers = new Map<string, string>();
  const headings = Array<number>(9).fill(0);
  let figureCounter = 0;
  let tableCounter = 0;
  const listCounters = new Map<string, number[]>();
  let previousList = '';
  let listGroup = 0;

  for (const block of blocks) {
    const format = style.elements[block.type];
    if (['numbered-list', 'unordered-list', 'lettered-list', 'bibliography-item'].includes(block.type)) {
      const level = Math.max(1, Math.min(9, block.source?.listLevel ?? 1));
      const key = block.source?.listId
        ? block.type + ':' + block.source.listId
        : previousList === block.type
          ? previousList + listGroup
          : block.type + ++listGroup;
      const counters = listCounters.get(key) ?? Array<number>(9).fill(0);
      counters[level - 1] = block.source?.listStartAt ?? counters[level - 1] + 1;
      for (let index = level; index < 9; index++) counters[index] = 0;
      listCounters.set(key, counters);
      const kind =
        format.listNumberFormat ??
        (block.type === 'lettered-list'
          ? 'LowerRussianLetter'
          : block.type === 'unordered-list'
            ? 'Bullet'
            : 'Arabic');
      const marker =
        format.listMarker ?? (kind === 'Bullet' ? '•' : block.type === 'lettered-list' ? '%1)' : '%1.');
      const value = format.includeParentNumbers
        ? counters
            .slice(0, level)
            .map((number) => formattedListNumber(number, kind))
            .join('.')
        : formattedListNumber(counters[level - 1], kind);
      numbers.set(block.id, marker.replace(/%[1-9]/g, value));
      previousList = block.type;
      continue;
    }
    previousList = '';

    switch (block.type) {
      case 'heading-1':
      case 'heading-2':
      case 'heading-3':
      case 'heading-5':
      case 'heading-6':
      case 'heading-7':
      case 'heading-8':
      case 'heading-9':
      case 'heading-4': {
        if (isStructuralHeading(block)) break;
        const level = Number(block.type.slice(-1)) - 1;
        headings[level] += 1;
        for (let deeper = level + 1; deeper < headings.length; deeper += 1) headings[deeper] = 0;
        const path = headings.slice(0, level + 1);
        // Подраздел без родительского раздела не нумеруется, чтобы не получить «0.1».
        const rule = style.headingNumbering;
        if (
          format.autoNumber &&
          (rule?.enabled ?? true) &&
          level < (rule?.maximumDepth ?? 4) &&
          path.every((part) => part > 0)
        )
          numbers.set(
            block.id,
            path.join(rule?.separator ?? '.') + ((rule?.trailingPeriod ?? true) ? '.' : ''),
          );
        break;
      }
      case 'figure-caption':
        figureCounter += 1;
        numbers.set(block.id, `Рисунок ${figureCounter} —`);
        break;
      case 'table-caption':
        tableCounter += 1;
        numbers.set(block.id, `Таблица ${tableCounter} —`);
        break;
      default:
        break;
    }
  }

  for (const block of blocks) {
    if (block.source?.displayNumber != null) numbers.set(block.id, block.source.displayNumber);
  }
  return numbers;
}

function formattedListNumber(value: number, format: string): string {
  if (format === 'DecimalZero') return String(value).padStart(2, '0');
  if (format.endsWith('Roman')) {
    let remaining = value;
    let result = '';
    for (const [number, token] of [
      [1000, 'M'],
      [900, 'CM'],
      [500, 'D'],
      [400, 'CD'],
      [100, 'C'],
      [90, 'XC'],
      [50, 'L'],
      [40, 'XL'],
      [10, 'X'],
      [9, 'IX'],
      [5, 'V'],
      [4, 'IV'],
      [1, 'I'],
    ] as const)
      while (remaining >= number) {
        result += token;
        remaining -= number;
      }
    return format === 'LowerRoman' ? result.toLowerCase() : result;
  }
  if (format.includes('Letter')) {
    const alphabet = format.includes('Russian')
      ? 'абвгдежзийклмнопрстуфхцчшщъыьэюя'
      : 'abcdefghijklmnopqrstuvwxyz';
    let number = value;
    let result = '';
    while (number > 0) {
      number--;
      result = alphabet[number % alphabet.length] + result;
      number = Math.floor(number / alphabet.length);
    }
    return format.startsWith('Upper') ? result.toUpperCase() : result;
  }
  return String(value);
}
