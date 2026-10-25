import type { DocumentBlock } from '../../demo/types';
import type { ServerBlock } from '../../api/documents';
import { AppButton } from '../../components/app/AppButton';
import styles from './ServerEditorPage.module.css';

interface BlockPropertiesToolbarProps {
  block: DocumentBlock;
  linkText: string;
  linkUrl: string;
  onLinkTextChange: (text: string) => void;
  onLinkUrlChange: (url: string) => void;
  onSetLink: (remove: boolean) => void;
  onUpdateSource: (changes: Partial<ServerBlock>) => void;
}

const LIST_TYPES = new Set(['numbered-list', 'unordered-list', 'lettered-list', 'bibliography-item']);

export function BlockPropertiesToolbar({
  block, linkText, linkUrl, onLinkTextChange, onLinkUrlChange, onSetLink, onUpdateSource,
}: BlockPropertiesToolbarProps) {
  return (
    <div className={styles.toolbar} aria-label="Ссылки и параметры списка">
      <label>
        Текст ссылки
        <input value={linkText} placeholder="Весь абзац, если пусто" onChange={(event) => onLinkTextChange(event.target.value)} />
      </label>
      <label>
        Адрес
        <input value={linkUrl} placeholder="https://example.org" onChange={(event) => onLinkUrlChange(event.target.value)} />
      </label>
      <AppButton size="sm" onClick={() => onSetLink(false)}>Добавить ссылку</AppButton>
      <AppButton size="sm" onClick={() => onSetLink(true)}>Убрать ссылку</AppButton>
      <label>
        Закладка
        <input value={block.source?.bookmark ?? ''} placeholder="chapter_1"
          onChange={(event) => onUpdateSource({ bookmark: event.target.value || null })} />
      </label>
      {LIST_TYPES.has(block.type) && (
        <>
          <label>
            Уровень
            <input type="number" min={1} max={9} value={block.source?.listLevel ?? 1}
              onChange={(event) => onUpdateSource({ listLevel: Math.max(1, Math.min(9, Number(event.target.value))) })} />
          </label>
          <AppButton size="sm" onClick={() => onUpdateSource({ listStartAt: 1 })}>Начать список заново</AppButton>
        </>
      )}
    </div>
  );
}
