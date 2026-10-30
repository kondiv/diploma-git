import type { DocumentSection } from '../../api/models/documentTemplates';
import { AppButton } from '../../components/app/AppButton';
import { Select, TextInput } from '../../components/app/Field';
import { PlusIcon, TrashIcon } from '../../components/icons';
import styles from './TemplatesPage.module.css';

const MAX_SECTIONS = 200;

export function TemplateSectionsEditor({
  sections,
  onChange,
}: {
  sections: DocumentSection[];
  onChange: (sections: DocumentSection[]) => void;
}) {
  const replace = (index: number, next: DocumentSection) =>
    onChange(sections.map((section, i) => (i === index ? next : section)));
  const move = (index: number, offset: number) => {
    const next = [...sections];
    [next[index], next[index + offset]] = [next[index + offset], next[index]];
    onChange(next);
  };

  return (
    <div className={styles.sections}>
      <ol className={styles.sectionList}>
        {sections.map((section, index) => (
          <li key={section.key} className={styles.sectionRow}>
            <span className={styles.sectionIndex}>{index + 1}</span>
            <TextInput
              className={styles.sectionTitle}
              aria-label={`Название раздела ${index + 1}`}
              value={section.title}
              maxLength={200}
              placeholder="Название раздела"
              onChange={(event) => replace(index, { ...section, title: event.target.value })}
            />
            <Select
              className={styles.sectionKind}
              aria-label={`Тип раздела ${index + 1}`}
              value={section.kind === 'Chapter' ? `Heading${section.headingLevel ?? 1}` : section.kind}
              onChange={(event) =>
                replace(index, {
                  ...section,
                  kind: event.target.value.startsWith('Heading')
                    ? 'Chapter'
                    : (event.target.value as DocumentSection['kind']),
                  headingLevel: event.target.value.startsWith('Heading')
                    ? Number(event.target.value.slice(7))
                    : null,
                })
              }
            >
              <option value="TableOfContents">Содержание</option>
              <option value="Structural">Структурный заголовок</option>
              {[1, 2, 3, 4, 5, 6, 7, 8, 9].map((level) => (
                <option key={level} value={`Heading${level}`}>
                  Заголовок {level}
                </option>
              ))}
              <option value="Bibliography">Список источников</option>
              <option value="Appendix">Приложение</option>
            </Select>
            <div className={styles.sectionActions}>
              <button
                type="button"
                className={styles.iconButton}
                disabled={index === 0}
                onClick={() => move(index, -1)}
                aria-label={`Поднять раздел ${index + 1}`}
                title="Выше"
              >
                ↑
              </button>
              <button
                type="button"
                className={styles.iconButton}
                disabled={index === sections.length - 1}
                onClick={() => move(index, 1)}
                aria-label={`Опустить раздел ${index + 1}`}
                title="Ниже"
              >
                ↓
              </button>
              <button
                type="button"
                className={`${styles.iconButton} ${styles.iconDanger}`}
                onClick={() => onChange(sections.filter((_, i) => i !== index))}
                aria-label={`Удалить раздел ${index + 1}`}
                title="Удалить раздел"
              >
                <TrashIcon size={16} stroke="currentColor" />
              </button>
            </div>
          </li>
        ))}
      </ol>
      {sections.length === 0 && <p className={styles.muted}>Разделов пока нет — добавьте первый.</p>}
      <AppButton
        size="sm"
        variant="ghost"
        icon={<PlusIcon size={16} stroke="currentColor" />}
        disabled={sections.length >= MAX_SECTIONS}
        onClick={() =>
          onChange([
            ...sections,
            {
              key: `section-${crypto.randomUUID()}`,
              title: 'Новый раздел',
              kind: 'Chapter',
              headingLevel: 1,
              required: true,
              repeatable: false,
              children: [],
            },
          ])
        }
      >
        Добавить раздел
      </AppButton>
    </div>
  );
}
