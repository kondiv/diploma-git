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
    block.type === 'heading-1' && STRUCTURAL_HEADINGS.includes(block.text.trim().toLocaleLowerCase('ru'))
  );
}

/**
 * Номера блоков формирует система по стилю, а не ручной текст:
 * разделы «1», «1.1», «1.1.1»; нумерованный список «1)» в пределах одного перечисления;
 * источники «1.» сквозной нумерацией; подписи «Рисунок N —».
 */
export function computeNumbers(blocks: DocumentBlock[], style: DemoStyle): Map<string, string> {
  const numbers = new Map<string, string>();
  const headings = [0, 0, 0];
  let listCounter = 0;
  let bibliographyCounter = 0;
  let figureCounter = 0;

  for (const block of blocks) {
    if (block.type !== 'numbered-list') listCounter = 0;
    const format = style.elements[block.type];

    switch (block.type) {
      case 'heading-1':
      case 'heading-2':
      case 'heading-3': {
        if (isStructuralHeading(block)) break;
        const level = Number(block.type.slice(-1)) - 1;
        headings[level] += 1;
        for (let deeper = level + 1; deeper < headings.length; deeper += 1) headings[deeper] = 0;
        const path = headings.slice(0, level + 1);
        // Подраздел без родительского раздела не нумеруется, чтобы не получить «0.1».
        if (format.autoNumber && path.every((part) => part > 0)) numbers.set(block.id, path.join('.'));
        break;
      }
      case 'numbered-list':
        listCounter += 1;
        if (format.autoNumber) numbers.set(block.id, `${listCounter})`);
        break;
      case 'unordered-list':
        numbers.set(block.id, '•');
        break;
      case 'bibliography-item':
        bibliographyCounter += 1;
        if (format.autoNumber) numbers.set(block.id, `${bibliographyCounter}.`);
        break;
      case 'figure-caption':
        figureCounter += 1;
        numbers.set(block.id, `Рисунок ${figureCounter} —`);
        break;
      default:
        break;
    }
  }

  return numbers;
}
