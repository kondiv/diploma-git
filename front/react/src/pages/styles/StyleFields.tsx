import type { DocumentStyleDefinition, StyleObject, StyleValue } from '../../api/documents';
import { Checkbox, Field, Select, TextInput } from '../../components/app/Field';
import { AppButton } from '../../components/app/AppButton';
import styles from './StyleEditorPage.module.css';

const LABELS: Record<string, string> = {
  firstNumberedPage: 'Начать нумерацию с физической страницы',
  Heading5: 'Заголовок 5', Heading6: 'Заголовок 6', Heading7: 'Заголовок 7', Heading8: 'Заголовок 8', Heading9: 'Заголовок 9',
  firstPageHeader: 'Верхний: первая страница', firstPageFooter: 'Нижний: первая страница', evenPageHeader: 'Верхний: чётные страницы', evenPageFooter: 'Нижний: чётные страницы',
  includeParentNumbers: 'Многоуровневый номер с родительскими уровнями',
  Body: 'Основной текст', StructuralHeading: 'Структурный заголовок', Heading1: 'Заголовок 1', Heading2: 'Заголовок 2', Heading3: 'Заголовок 3', Heading4: 'Заголовок 4',
  UnorderedList: 'Маркированный список', LetteredList: 'Буквенный список', NumberedList: 'Нумерованный список',
  TocEntry1: 'Содержание: уровень 1', TocEntry2: 'Содержание: уровень 2', TocEntry3: 'Содержание: уровень 3', TocEntry4: 'Содержание: уровень 4',
  Figure: 'Рисунок', FigureCaption: 'Подпись к рисунку', Table: 'Таблица', TableCaption: 'Название таблицы', TableHeader: 'Заголовок таблицы', TableCell: 'Ячейка таблицы',
  Formula: 'Формула', FormulaExplanation: 'Расшифровка формулы', Note: 'Примечание', Footnote: 'Сноска', BibliographyItem: 'Источник', AppendixLabel: 'Обозначение приложения', AppendixTitle: 'Название приложения', TitlePage: 'Титульный лист',
  page: 'Страница', headerFooter: 'Колонтитулы', pageNumbering: 'Номера страниц', printMode: 'Печать', defaultLanguageTag: 'Язык проверки', autoHyphenation: 'Автоматические переносы',
  size: 'Формат бумаги', orientation: 'Ориентация', marginLeftMm: 'Поле слева, мм', marginRightMm: 'Поле справа, мм', marginTopMm: 'Поле сверху, мм', marginBottomMm: 'Поле снизу, мм', gutterMm: 'Переплёт, мм', mirrorMargins: 'Зеркальные поля', verticalAlignment: 'Вертикальное выравнивание',
  columns: 'Колонки', count: 'Количество', spacingMm: 'Расстояние, мм', equalWidth: 'Одинаковая ширина', separator: 'Разделитель',
  headerDistanceMm: 'До верхнего колонтитула, мм', footerDistanceMm: 'До нижнего колонтитула, мм', differentFirstPage: 'Особая первая страница', differentOddAndEvenPages: 'Разные чётные и нечётные страницы', header: 'Верхний колонтитул', footer: 'Нижний колонтитул',
  enabled: 'Включено', text: 'Текст', alignment: 'Выравнивание', paragraph: 'Шрифт и абзац', startAt: 'Начать с номера', format: 'Формат нумерации', position: 'Положение', showOnFirstPage: 'Показывать на первой странице', prefix: 'Текст перед номером', suffix: 'Текст после номера',
  fontFamily: 'Название шрифта', fontSizePt: 'Размер шрифта, пт', color: 'Цвет текста', bold: 'Полужирный', italic: 'Курсив', underline: 'Подчёркивание', strikeThrough: 'Зачёркнутый', smallCaps: 'Малые прописные', textTransform: 'Регистр', characterSpacingPt: 'Межзнаковый интервал, пт', characterScalePercent: 'Масштаб символов, %',
  lineSpacing: 'Межстрочный интервал', mode: 'Режим', value: 'Значение', unit: 'Единица измерения', firstLineIndentMm: 'Первая строка / выступ (−), мм', leftIndentMm: 'Отступ слева, мм', rightIndentMm: 'Отступ справа, мм', spaceBeforeMm: 'Перед абзацем, мм', spaceAfterMm: 'После абзаца, мм',
  pageBreakBefore: 'С новой страницы', keepWithNext: 'Не отрывать от следующего', keepLinesTogether: 'Не разрывать абзац', widowControl: 'Запрет висячих строк', suppressHyphenation: 'Запрет переноса слов',
  advanced: 'Дополнительные параметры', underlinePattern: 'Вид подчёркивания', underlineColor: 'Цвет подчёркивания', doubleStrikeThrough: 'Двойное зачёркивание', scriptPosition: 'Верхний / нижний индекс', positionPt: 'Смещение относительно строки, пт', kerningPt: 'Кернинг от размера, пт', hidden: 'Скрытый текст', outline: 'Контур символов', shadow: 'Тень символов', highlightColor: 'Выделение текста', shadingColor: 'Заливка абзаца', contextualSpacing: 'Убирать интервалы между одинаковыми стилями', rightToLeft: 'Справа налево', defaultTabStopMm: 'Шаг табуляции, мм', tabs: 'Позиции табуляции', positionMm: 'Позиция, мм', leader: 'Заполнитель',
  borders: 'Границы абзаца', top: 'Верхняя', bottom: 'Нижняя', left: 'Левая', right: 'Правая', between: 'Между абзацами', pattern: 'Вид линии', widthPt: 'Толщина, пт', distancePt: 'Расстояние до текста, пт',
  list: 'Параметры списка', marker: 'Маркер / шаблон (%1)', numberFormat: 'Вид нумерации', level: 'Уровень', hangingIndentMm: 'Выступ, мм', restartAfterHigherLevel: 'Заново после старшего уровня',
  toc: 'Содержание', rightTabStopMm: 'Правая табуляция, мм', includePageNumber: 'Номер страницы', objectLayout: 'Расположение объекта', maxWidthPercent: 'Максимальная ширина, %', keepWithCaption: 'Не отрывать подпись', allowA3Section: 'Разрешить A3',
  caption: 'Подпись', label: 'Префикс подписи', endPunctuation: 'Завершающий знак', numbering: 'Нумерация', scope: 'Область нумерации', table: 'Оформление таблицы', borderWidthPt: 'Толщина границ, пт', borderColor: 'Цвет границ', cellPaddingMm: 'Поля ячеек, мм', repeatHeaderRow: 'Повторять заголовок', allowRowBreakAcrossPages: 'Перенос строк между страницами', widthMode: 'Режим ширины', widthPercent: 'Ширина, %',
  formula: 'Оформление формулы', formulaAlignment: 'Выравнивание формулы', numberAlignment: 'Выравнивание номера', numberTemplate: 'Шаблон номера', blankLinesBefore: 'Пустых строк до', blankLinesAfter: 'Пустых строк после', footnote: 'Оформление сносок', markerFormat: 'Знак сноски', separatorWidthMm: 'Длина разделителя, мм', separatorThicknessPt: 'Толщина разделителя, пт', restartEachPage: 'Начинать счётчик на каждой странице',
  headingNumbering: 'Нумерация заголовков', maximumDepth: 'Максимальная глубина', numberSuffix: 'Знак после номера', trailingPeriod: 'Точка после номера', objectNumbering: 'Нумерация объектов', figures: 'Рисунки', tables: 'Таблицы', formulas: 'Формулы', restartInAppendix: 'Заново в приложении',
  crossReferences: 'Перекрёстные ссылки', requireFigureReferences: 'Требовать ссылки на рисунки', requireTableReferences: 'Требовать ссылки на таблицы', requireFormulaReferences: 'Требовать ссылки на формулы', requireAppendixReferences: 'Требовать ссылки на приложения', tableOfContents: 'Автоматическое содержание', autoGenerate: 'Формировать автоматически', minimumHeadingLevel: 'Первый уровень', maximumHeadingLevel: 'Последний уровень', includeStructuralHeadings: 'Структурные заголовки', includePageNumbers: 'Номера страниц', useDotLeader: 'Отточие',
  bibliography: 'Библиография', descriptionStandard: 'Стандарт описания', citationStandard: 'Стандарт ссылок', ordering: 'Порядок источников', citationTemplate: 'Шаблон ссылки', appendices: 'Приложения', startOnNewPage: 'С новой страницы', requireTextReference: 'Требовать ссылку в тексте', designationSequence: 'Буквы обозначений', restartObjectNumbering: 'Заново нумеровать объекты',
  formattingControl: 'Проверки оформления', manualFormatting: 'Ручное оформление', validateStructure: 'Проверять структуру', validateNumbering: 'Проверять нумерацию', validateCrossReferences: 'Проверять ссылки', validateForbiddenHyphenationInHeadings: 'Проверять переносы в заголовках',
  sectionKind: 'Вид раздела', blockStyles: 'Переопределения блоков', kind: 'Вид блока', firstBlockStartsOnNewPage: 'Первый блок с новой страницы', defaultHeadingBlock: 'Стиль заголовка раздела', showNumber: 'Показывать номер',
  hyperlinkColor: 'Цвет гиперссылки', hyperlinkUnderline: 'Подчёркивать гиперссылки', headerEnabled: 'Верхний колонтитул включён', footerEnabled: 'Нижний колонтитул включён', headerText: 'Текст верхнего колонтитула', footerText: 'Текст нижнего колонтитула',
};
// oxlint-disable-next-line react/only-export-components -- navigation and fields share the same labels
export const styleLabel = (key: string) => LABELS[key] ?? key;
const OPTIONS: Record<string, string[]> = {
  size: ['A4', 'A3'], orientation: ['Portrait', 'Landscape'], alignment: ['Left', 'Center', 'Right', 'Justify'], verticalAlignment: ['Top', 'Center', 'Bottom', 'Justify'],
  printMode: ['OneSided', 'TwoSided'], textTransform: ['None', 'Uppercase', 'Lowercase'], mode: ['Multiple', 'Exact', 'AtLeast'], unit: ['Multiplier', 'Point'],
  format: ['Arabic', 'UpperRoman', 'LowerRoman', 'UpperLetter', 'LowerLetter'],
  numberFormat: ['Bullet', 'Arabic', 'LowerRussianLetter', 'UpperRussianLetter', 'LowerLetter', 'UpperLetter', 'LowerRoman', 'UpperRoman', 'DecimalZero'],
  underlinePattern: ['Single', 'Double', 'Dotted', 'Dash', 'Wave', 'Thick', 'Words'], pattern: ['Single', 'Double', 'Dotted', 'Dashed', 'Thick', 'Wave'], scriptPosition: ['Baseline', 'Superscript', 'Subscript'],
  leader: ['None', 'Dots', 'Dashes', 'Line'], scope: ['Continuous', 'WithinSection', 'WithinAppendix'], widthMode: ['AutoFitContents', 'AutoFitWindow', 'Fixed'],
  markerFormat: ['ArabicSuperscript', 'Asterisk'], ordering: ['FirstCitation', 'Alphabetical'], manualFormatting: ['Allow', 'Warn', 'Reject'],
  sectionKind: ['TitlePage', 'TableOfContents', 'Structural', 'Chapter', 'Bibliography', 'Appendix'],
};
const OPTION_LABELS: Record<string, string> = {
  Portrait: 'Книжная', Landscape: 'Альбомная', Left: 'Слева', Center: 'По центру', Right: 'Справа', Justify: 'По ширине', Top: 'Сверху', Bottom: 'Снизу',
  OneSided: 'Односторонняя', TwoSided: 'Двусторонняя', None: 'Нет', Uppercase: 'ПРОПИСНЫЕ', Lowercase: 'строчные',
  Multiple: 'Множитель', Exact: 'Точно', AtLeast: 'Не менее', Multiplier: 'Множитель', Point: 'Пункты',
  Single: 'Одинарная', Double: 'Двойная', Dotted: 'Точечная', Dash: 'Штрихи', Dashed: 'Штриховая', Wave: 'Волна', Thick: 'Толстая', Words: 'Только слова',
  Baseline: 'Обычный', Superscript: 'Надстрочный', Subscript: 'Подстрочный', Decimal: 'По десятичной точке', Bar: 'Черта',
  Arabic: '1, 2, 3', UpperRoman: 'I, II, III', LowerRoman: 'i, ii, iii', UpperLetter: 'A, B, C', LowerLetter: 'a, b, c', LowerRussianLetter: 'а, б, в', UpperRussianLetter: 'А, Б, В', DecimalZero: '01, 02, 03', Bullet: 'Маркер',
  Dots: 'Точки', Dashes: 'Штрихи', Line: 'Линия', Continuous: 'Сквозная', WithinSection: 'Внутри раздела', WithinAppendix: 'Внутри приложения',
  FirstCitation: 'Первое упоминание', Alphabetical: 'По алфавиту', Allow: 'Разрешить', Warn: 'Предупреждать', Reject: 'Запретить',
};

function optionalDefault(key: string, definition: DocumentStyleDefinition): StyleValue {
  if (/Color$/.test(key)) return '#FFFF00';
  if (['firstPageHeader', 'firstPageFooter', 'evenPageHeader', 'evenPageFooter'].includes(key))
    return structuredClone(definition.layout.headerFooter[key.endsWith('Header') ? 'header' : 'footer']);
  if (key === 'page') return { size: null, orientation: null, marginLeftMm: null, marginRightMm: null, marginTopMm: null, marginBottomMm: null, gutterMm: null, mirrorMargins: null, verticalAlignment: null };
  if (key === 'headerFooter') return { headerEnabled: null, footerEnabled: null, headerText: null, footerText: null, headerDistanceMm: null, footerDistanceMm: null, differentFirstPage: null, differentOddAndEvenPages: null };
  if (key === 'pageNumbering') return { enabled: null, showNumber: null, startAt: null, firstNumberedPage: null, format: null, position: null };
  if (key === 'advanced') return structuredClone(definition.blockStyles.styles[0].paragraph.advanced);
  const body = definition.blockStyles.styles.find((block) => block.kind === 'Body')!.paragraph as unknown as StyleObject;
  if (key in body) return structuredClone(body[key]);
  const page = definition.layout.page as unknown as StyleObject;
  if (key in page) return page[key];
  if (key in definition.layout.pageNumbering) return definition.layout.pageNumbering[key];
  if (key === 'defaultHeadingBlock') return 'StructuralHeading';
  if (key === 'headerText' || key === 'footerText') return '';
  if (/Enabled$|^showNumber$|^firstBlock|^restart|^different/.test(key)) return true;
  if (/Mm$|Pt$/.test(key)) return 10;
  return true;
}

export function StyleFields({ value, path, onChange, definition }: {
  value: StyleValue | undefined; path: string; onChange: (value: StyleValue) => void; definition: DocumentStyleDefinition;
}) {
  const key = path.split('.').at(-1)!;
  if (value === undefined) return null;
  if (value === null) return <div className={styles.unset}><span className={styles.unsetLabel}>{styleLabel(key)}<small>наследуется / отключено</small></span>
    <AppButton size="sm" variant="ghost" onClick={() => onChange(optionalDefault(key, definition))}>Задать</AppButton></div>;
  if (Array.isArray(value)) {
    const used = value.flatMap((item) => item && typeof item === 'object' && !Array.isArray(item)
      ? [String(item.sectionKind ?? item.kind)] : []);
    const candidate = (key === 'blockStyles' ? definition.blockStyles.styles.map((block) => block.kind) : OPTIONS.sectionKind)
      .find((kind) => !used.includes(kind));
    const add = () => {
      const positions = value.flatMap((item) => item && typeof item === 'object' && !Array.isArray(item) ? [Number(item.positionMm) || 0] : []);
      const item: StyleObject = key === 'tabs' ? { positionMm: Math.max(0, ...positions) + 12.5, alignment: 'Left', leader: 'None' }
        : key === 'blockStyles' ? { kind: candidate ?? 'Body', paragraph: {} }
        : { sectionKind: candidate ?? 'Chapter', page: null, headerFooter: null, pageNumbering: null, firstBlockStartsOnNewPage: null, defaultHeadingBlock: null, restartObjectNumbering: null, blockStyles: [] };
      onChange([...value, item]);
    };
    return <div className={styles.checks}>{value.map((item, index) => <details key={index} className={styles.group} open={key === 'tabs'}>
      <summary className={styles.groupSummary}>{typeof item === 'object' && item && !Array.isArray(item) ? styleLabel(String(item.sectionKind ?? item.kind ?? `${styleLabel(key)} ${index + 1}`)) : index + 1}</summary>
      <StyleFields value={item} path={`${path}.${index}`} definition={definition} onChange={(next) => onChange(value.map((previous, i) => i === index ? next : previous))} />
      <div className={styles.groupActions}><AppButton size="sm" variant="ghost" onClick={() => onChange(value.filter((_, i) => i !== index))}>Убрать</AppButton></div>
    </details>)}{(key === 'tabs' || candidate) && <AppButton size="sm" variant="ghost" className={styles.addItem} onClick={add}>Добавить {styleLabel(key).toLowerCase()}</AppButton>}</div>;
  }
  if (typeof value === 'object') {
    let entries = Object.entries(value);
    if (/sectionOverrides\.\d+$/.test(path)) {
      const defaults = { sectionKind: 'Chapter', page: null, headerFooter: null, pageNumbering: null, firstBlockStartsOnNewPage: null, defaultHeadingBlock: null, restartObjectNumbering: null, blockStyles: [] };
      entries = Object.entries({ ...defaults, ...value });
    }
    if (/blockStyles\.\d+\.paragraph$/.test(path)) {
      const body = definition.blockStyles.styles.find((item) => item.kind === 'Body')!.paragraph;
      entries = Object.entries({ ...Object.fromEntries(Object.keys(body).map((name) => [name, null])), ...value });
    }
    return <div className={styles.checks}>{entries.map(([name, child]) => {
      const update = (next: StyleValue) => {
        const result = { ...value, [name]: next };
        if (name === 'mode' && path.endsWith('lineSpacing')) {
          result.unit = next === 'Multiple' ? 'Multiplier' : 'Point';
          result.value = next === 'Multiple' ? 1.5 : 18;
        }
        onChange(result);
      };
      return child && typeof child === 'object' ? <details key={name} className={styles.group} open={name === 'paragraph'}>
        <summary className={styles.groupSummary}>{styleLabel(name)}</summary><StyleFields value={child} path={`${path}.${name}`} definition={definition} onChange={update} />
      </details> : <div key={name} className={styles.fields}>
        <StyleFields value={child} path={`${path}.${name}`} definition={definition} onChange={update} />
        {/sectionOverrides/.test(path) && child !== null && !['kind', 'sectionKind'].includes(name)
          && <AppButton size="sm" variant="ghost" className={styles.fieldAction} onClick={() => update(null)}>Наследовать</AppButton>}
        {['highlightColor', 'shadingColor'].includes(name) && child !== null && <AppButton size="sm" variant="ghost" className={styles.fieldAction} onClick={() => update(null)}>Без цвета</AppButton>}
      </div>;
    })}</div>;
  }
  if (typeof value === 'boolean') return <Checkbox checked={value} label={styleLabel(key)} onChange={(event) => onChange(event.target.checked)} />;
  let options = OPTIONS[key];
  if (key === 'alignment' && path.includes('.tabs.')) options = ['Left', 'Center', 'Right', 'Decimal', 'Bar'];
  if (key === 'position') options = path.includes('caption') ? ['Above', 'Below'] : ['TopLeft', 'TopCenter', 'TopRight', 'BottomLeft', 'BottomCenter', 'BottomRight'];
  if (key === 'kind' || key === 'defaultHeadingBlock') options = definition.blockStyles.styles.map((block) => block.kind);
  return <Field label={styleLabel(key)}>{(id) => options ? <Select id={id} value={String(value)} onChange={(event) => onChange(event.target.value)}>
    {[...new Set([...options, String(value)])].map((option) => <option key={option} value={option}>{OPTION_LABELS[option] ?? styleLabel(option)}</option>)}
  </Select> : <TextInput id={id} type={typeof value === 'number' ? 'number' : /color$/i.test(key) ? 'color' : 'text'} value={value}
    step={key === 'fontSizePt' ? 0.5 : 'any'} onChange={(event) => { const next = typeof value === 'number' ? Number(event.target.value) : event.target.value; if (typeof next !== 'number' || Number.isFinite(next)) onChange(next); }} />}</Field>;
}
