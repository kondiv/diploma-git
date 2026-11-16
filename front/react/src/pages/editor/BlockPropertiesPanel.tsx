import type { DocumentBlock } from '../../demo/types';
import type { ServerBlock } from '../../api/documents';
import { AppButton } from '../../components/app/AppButton';
import { Field, TextInput } from '../../components/app/Field';
import { LIST_TYPES } from './documentToolbarState';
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
                  event.target.value !== '' && event.target.validity.valid && onUpdateSource({ listLevel: Number(event.target.value) })
                }
              />
            )}
          </Field>
          {block.type !== 'unordered-list' && (
            <Field label="Начальный номер" hint="Пусто — продолжить нумерацию.">
              {(id, describedBy) => (
                <TextInput key={`${block.id}-${block.source?.listStartAt ?? 'continue'}`}
                  id={id} aria-describedby={describedBy} type="number" min={1} max={999999}
                  defaultValue={block.source?.listStartAt ?? ''} placeholder="Продолжить"
                  onBlur={event => {
                    if (!event.target.validity.valid) return;
                    const value = event.target.value === '' ? null : Number(event.target.value);
                    if (value !== (block.source?.listStartAt ?? null)) onUpdateSource({ listStartAt: value });
                  }} />
              )}
            </Field>
          )}
        </div>
      )}
      {LIST_TYPES.has(block.type) && block.type !== 'unordered-list' && (
        <div className={styles.propertiesActions}>
          <AppButton size="sm" onClick={() => onUpdateSource({ listStartAt: 1 })}>Начать с 1</AppButton>
          <AppButton size="sm" variant="ghost" onClick={() => onUpdateSource({ listStartAt: null })}>
            Продолжить нумерацию
          </AppButton>
        </div>
      )}
    </div>
  );
}
