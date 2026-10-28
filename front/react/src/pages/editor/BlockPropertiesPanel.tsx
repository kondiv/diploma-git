import type { DocumentBlock } from '../../demo/types';
import type { ServerBlock } from '../../api/documents';
import { AppButton } from '../../components/app/AppButton';
import { Field, TextInput } from '../../components/app/Field';
import styles from './ServerEditorPage.module.css';

interface BlockPropertiesPanelProps {
  block: DocumentBlock;
  linkText: string;
  linkUrl: string;
  onLinkTextChange: (text: string) => void;
  onLinkUrlChange: (url: string) => void;
  onSetLink: (remove: boolean) => void;
  onUpdateSource: (changes: Partial<ServerBlock>) => void;
}

const LIST_TYPES = new Set(['numbered-list', 'unordered-list', 'lettered-list', 'bibliography-item']);

/** Ссылка, закладка и параметры списка выбранного абзаца — содержимое выпадающей панели «Ссылка». */
export function BlockPropertiesPanel({
  block,
  linkText,
  linkUrl,
  onLinkTextChange,
  onLinkUrlChange,
  onSetLink,
  onUpdateSource,
}: BlockPropertiesPanelProps) {
  return (
    <div className={styles.properties}>
      <Field label="Текст ссылки" hint="Пусто — ссылкой станет весь абзац.">
        {(id, describedBy) => (
          <TextInput
            id={id}
            aria-describedby={describedBy}
            value={linkText}
            placeholder="Фрагмент абзаца"
            onChange={(event) => onLinkTextChange(event.target.value)}
          />
        )}
      </Field>
      <Field label="Адрес">
        {(id) => (
          <TextInput
            id={id}
            value={linkUrl}
            placeholder="https://example.org или #закладка"
            onChange={(event) => onLinkUrlChange(event.target.value)}
          />
        )}
      </Field>
      <div className={styles.propertiesActions}>
        <AppButton size="sm" variant="primary" onClick={() => onSetLink(false)}>
          Добавить ссылку
        </AppButton>
        <AppButton size="sm" variant="ghost" onClick={() => onSetLink(true)}>
          Убрать
        </AppButton>
      </div>
      <Field label="Закладка" hint="На неё можно сослаться адресом #имя.">
        {(id, describedBy) => (
          <TextInput
            id={id}
            aria-describedby={describedBy}
            value={block.source?.bookmark ?? ''}
            placeholder="chapter_1"
            onChange={(event) => onUpdateSource({ bookmark: event.target.value || null })}
          />
        )}
      </Field>
      {LIST_TYPES.has(block.type) && (
        <div className={styles.propertiesRow}>
          <Field label="Уровень списка">
            {(id) => (
              <TextInput
                id={id}
                type="number"
                min={1}
                max={9}
                value={block.source?.listLevel ?? 1}
                onChange={(event) =>
                  onUpdateSource({ listLevel: Math.max(1, Math.min(9, Number(event.target.value))) })
                }
              />
            )}
          </Field>
          <AppButton size="sm" onClick={() => onUpdateSource({ listStartAt: 1 })}>
            Начать заново
          </AppButton>
        </div>
      )}
    </div>
  );
}
