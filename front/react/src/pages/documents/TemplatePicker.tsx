import { useMemo } from 'react';
import type { DocumentStyle } from '../../api/documents';
import type { DocumentSection, DocumentTemplate } from '../../api/models/documentTemplates';
import { Badge } from '../../components/app/Badge';
import { elementCss } from '../../demo/styleCss';
import type { BlockType } from '../../demo/types';
import { styleFromServer } from '../../documents/serverModel';
import { plural } from '../../utils/format';
import styles from './TemplatePicker.module.css';

/** Фиктивный текст одинаков для всех шаблонов: различаются заголовок и оформление. */
const SAMPLE_TEXT =
  'Актуальность работы определяется ростом числа задач, которые требуют новых подходов. В ней рассмотрены существующие решения, обоснован выбор метода и приведены результаты проверки.';

function flatten(sections: DocumentSection[]): DocumentSection[] {
  return sections.flatMap((section) => [section, ...flatten(section.children)]);
}

/** Разделы, которые человек увидит как текст работы: без титульного листа и автоматического содержания. */
const contentSections = (template: DocumentTemplate) =>
  flatten(template.structure.sections).filter(
    (section) => section.kind !== 'TitlePage' && section.kind !== 'TableOfContents',
  );

const headingType = (section: DocumentSection): BlockType =>
  section.kind === 'Chapter' ? (`heading-${section.headingLevel ?? 1}` as BlockType) : 'structural-heading';

/** «ВВЕДЕНИЕ» → «Введение»: в описании заглавные буквы только мешают читать. */
function readableTitle(title: string) {
  const trimmed = title.trim();
  return trimmed === trimmed.toLocaleUpperCase('ru')
    ? trimmed.charAt(0) + trimmed.slice(1).toLocaleLowerCase('ru')
    : trimmed;
}

/** У шаблона на сервере нет описания, поэтому оно собирается из его разделов. */
function describe(template: DocumentTemplate) {
  const sections = flatten(template.structure.sections).filter((section) => section.kind !== 'TitlePage');
  if (!sections.length) return 'Разделы пока не заданы.';
  const names = sections.slice(0, 3).map((section) => readableTitle(section.title));
  const rest = sections.length - names.length;
  return `${plural(sections.length, ['раздел', 'раздела', 'разделов'])}: ${names.join(', ')}${rest > 0 ? ' и др.' : '.'}`;
}

function TemplatePreview({
  heading,
  style,
}: {
  heading: DocumentSection | null;
  style: DocumentStyle | null;
}) {
  const format = useMemo(() => styleFromServer(style), [style]);
  return (
    <span className={styles.thumb} aria-hidden="true">
      <span className={styles.sheet}>
        {heading && (
          <span className={styles.sheetContent}>
            <span className={styles.sheetLine} style={elementCss(format.elements[headingType(heading)])}>
              {heading.title}
            </span>
            <span className={styles.sheetLine} style={elementCss(format.elements.body)}>
              {SAMPLE_TEXT}
            </span>
          </span>
        )}
      </span>
    </span>
  );
}

function TemplateCard({
  name,
  description,
  system,
  checked,
  heading,
  style,
  onSelect,
}: {
  name: string;
  description: string;
  system?: boolean;
  checked: boolean;
  heading: DocumentSection | null;
  style: DocumentStyle | null;
  onSelect: () => void;
}) {
  return (
    <label className={checked ? styles.cardActive : styles.card}>
      <input type="radio" name="template" className={styles.radio} checked={checked} onChange={onSelect} />
      <TemplatePreview heading={heading} style={style} />
      <span className={styles.info}>
        <span className={styles.name}>{name}</span>
        <span className={styles.description}>{description}</span>
        {system && <Badge tone="violet">Системный</Badge>}
      </span>
    </label>
  );
}

/** Выбор структуры документа: карточка показывает первый заголовок шаблона в стиле этого шаблона. */
export function TemplatePicker({
  templates,
  styleList,
  selectedId,
  onSelect,
}: {
  templates: DocumentTemplate[];
  /** Стили для предпросмотра; пока не загружены, карточка показывает системное оформление. */
  styleList: DocumentStyle[];
  selectedId: string;
  onSelect: (id: string) => void;
}) {
  const fallback = styleList.find((style) => style.isSystem) ?? null;
  return (
    <div className={styles.grid} role="radiogroup" aria-label="Структура документа">
      <TemplateCard
        name="Без шаблона"
        description="Пустой документ: структуру зададите сами."
        checked={selectedId === ''}
        heading={null}
        style={fallback}
        onSelect={() => onSelect('')}
      />
      {templates.map((template) => (
        <TemplateCard
          key={template.id}
          name={template.name}
          description={describe(template)}
          system={template.isSystem}
          checked={selectedId === template.id}
          heading={contentSections(template)[0] ?? null}
          style={styleList.find((style) => style.id === template.styleId) ?? fallback}
          onSelect={() => onSelect(template.id)}
        />
      ))}
    </div>
  );
}
