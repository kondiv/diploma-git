import type { ChangeEvent, ReactNode } from 'react';
import { Link } from 'react-router';
import type { DocumentStyle, ServerBlock } from '../../api/documents';
import { usePopover } from '../../components/app/usePopover';
import {
  BulletListIcon,
  ChevronDownIcon,
  ColumnsIcon,
  CommentIcon,
  DocumentIcon,
  ImageIcon,
  LinkIcon,
  ListIcon,
  NumberedListIcon,
  PlusIcon,
  SettingsIcon,
} from '../../components/icons';
import { BLOCK_LABELS } from '../../demo/styleDefaults';
import type { BlockType } from '../../demo/types';
import { SERVER_BLOCK_TYPES } from '../../documents/serverModel';
import { OBJECT_TYPES } from './DocumentObject';
import styles from './ServerEditorPage.module.css';

interface DocumentToolbarProps {
  readOnly: boolean;
  activeType?: BlockType;
  assignedStyle: DocumentStyle | null;
  availableStyles?: DocumentStyle[];
  hasStylesError: boolean;
  /** Ссылка, закладка и параметры списка выбранного абзаца; `null` — курсор не в текстовом абзаце. */
  blockProperties: ReactNode;
  onReloadStyles: () => void;
  onApplyStyle: (id: string) => void;
  onSetType: (type: BlockType) => void;
  onToggleBold: () => void;
  onInsertImage: (file: File) => void;
  onCreateTable: () => void;
  onInsertObject: (block: ServerBlock) => void;
  onUpdateContents: () => void;
}

function isAvailableTextBlock(type: string, style: DocumentStyle | null) {
  if (OBJECT_TYPES.has(type) || ['figure-caption', 'table-caption'].includes(type)) return false;
  if (!type.startsWith('heading-') || Number(type.slice(-1)) <= 4) return true;
  return style?.definition.blockStyles.styles.some((block) => block.kind === `Heading${type.slice(-1)}`);
}

/** Виды абзацев по назначению: в списке выбора заголовки, списки и приложения идут отдельными группами. */
const BLOCK_GROUPS: { label: string; types: BlockType[] }[] = [
  { label: 'Текст', types: ['body', 'note'] },
  {
    label: 'Заголовки',
    types: ['structural-heading', 'heading-1', 'heading-2', 'heading-3', 'heading-4', 'heading-5', 'heading-6', 'heading-7', 'heading-8', 'heading-9'],
  },
  { label: 'Списки', types: ['numbered-list', 'unordered-list', 'lettered-list', 'bibliography-item'] },
  { label: 'Приложения', types: ['appendix-label', 'appendix-title'] },
];

// Кнопки панели не забирают фокус у абзаца: иначе пропало бы выделение для «Ж» и вида блока.
const keepFocus = (event: { preventDefault: () => void }) => event.preventDefault();

export function DocumentToolbar({
  readOnly, activeType, assignedStyle, availableStyles, hasStylesError, blockProperties, onReloadStyles,
  onApplyStyle, onSetType, onToggleBold, onInsertImage, onCreateTable, onInsertObject, onUpdateContents,
}: DocumentToolbarProps) {
  const { open: insertOpen, toggle: toggleInsert, close: closeInsert, ref: insertRef } = usePopover();
  const { open: propertiesOpen, toggle: toggleProperties, ref: propertiesRef } = usePopover();
  const blockGroups = BLOCK_GROUPS
    .map((group) => ({ ...group, types: group.types.filter((type) => isAvailableTextBlock(type, assignedStyle)) }))
    .filter((group) => group.types.length > 0);
  const assignedStyleMissing = assignedStyle && !availableStyles?.some((style) => style.id === assignedStyle.id);

  const handleImageChange = (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    if (file) onInsertImage(file);
    event.target.value = '';
    closeInsert();
  };

  const listButton = (type: BlockType, label: string, icon: ReactNode) => {
    const supported = SERVER_BLOCK_TYPES.has(type);
    return (
      <button type="button"
        className={activeType === type ? styles.toolActive : styles.tool}
        onMouseDown={keepFocus}
        onClick={() => onSetType(activeType === type ? 'body' : type)}
        aria-pressed={activeType === type}
        aria-label={label}
        disabled={readOnly || !supported}
        title={supported ? label : 'Этот вид блока пока не поддерживается.'}
      >
        {icon}
      </button>
    );
  };

  const insert = (action: () => void) => () => { action(); closeInsert(); };

  return (
    <div className={styles.toolbar} role="toolbar" aria-label="Оформление абзаца">
      <div className={styles.toolGroup}>
        <select className={styles.blockSelect} aria-label="Вид блока" disabled={readOnly} value={activeType ?? 'body'}
          onChange={(event) => onSetType(event.target.value as BlockType)}>
          {blockGroups.map((group) => (
            <optgroup key={group.label} label={group.label}>
              {group.types.map((type) => <option key={type} value={type}>{BLOCK_LABELS[type]}</option>)}
            </optgroup>
          ))}
        </select>
        <button type="button" className={styles.tool} disabled={readOnly}
          title="Жирный (Ctrl+B)" aria-label="Жирный"
          onMouseDown={keepFocus} onClick={onToggleBold}>
          <strong className={styles.boldGlyph}>Ж</strong>
        </button>
      </div>

      <div className={styles.toolGroup}>
        {listButton('numbered-list', BLOCK_LABELS['numbered-list'], <NumberedListIcon size={17} stroke="currentColor" />)}
        {listButton('unordered-list', BLOCK_LABELS['unordered-list'], <BulletListIcon size={17} stroke="currentColor" />)}
      </div>

      <div className={styles.toolGroup}>
        <div className={styles.menuWrap} ref={insertRef}>
          <button type="button" className={insertOpen ? styles.toolActive : styles.tool} disabled={readOnly}
            aria-haspopup="menu" aria-expanded={insertOpen} onMouseDown={keepFocus} onClick={toggleInsert}>
            <PlusIcon size={16} stroke="currentColor" /> Вставить <ChevronDownIcon size={14} stroke="currentColor" />
          </button>
          {insertOpen && (
            <div className={styles.menu} role="menu">
              <label className={styles.menuItem} role="menuitem">
                <ImageIcon size={17} stroke="currentColor" /> Изображение
                <input type="file" accept="image/png,image/jpeg" onChange={handleImageChange} />
              </label>
              <button type="button" className={styles.menuItem} role="menuitem" onClick={insert(onCreateTable)}>
                <ColumnsIcon size={17} stroke="currentColor" /> Таблица
              </button>
              <button type="button" className={styles.menuItem} role="menuitem"
                onClick={insert(() => onInsertObject({ type: 'Footnote', text: 'Текст сноски' }))}>
                <CommentIcon size={17} stroke="currentColor" /> Сноска
              </button>
              <button type="button" className={styles.menuItem} role="menuitem" onClick={insert(onUpdateContents)}>
                <ListIcon size={17} stroke="currentColor" /> Оглавление
              </button>
              <button type="button" className={styles.menuItem} role="menuitem"
                onClick={insert(() => onInsertObject({ type: 'PageBreak', text: '' }))}>
                <DocumentIcon size={17} stroke="currentColor" /> Разрыв страницы
              </button>
            </div>
          )}
        </div>

        <div className={styles.menuWrap} ref={propertiesRef}>
          <button type="button" className={propertiesOpen ? styles.toolActive : styles.tool}
            disabled={readOnly || !blockProperties} aria-haspopup="dialog" aria-expanded={propertiesOpen}
            title={blockProperties ? 'Ссылка, закладка и параметры списка' : 'Поставьте курсор в абзац'}
            onMouseDown={keepFocus} onClick={toggleProperties}>
            <LinkIcon size={16} stroke="currentColor" /> Ссылка <ChevronDownIcon size={14} stroke="currentColor" />
          </button>
          {propertiesOpen && blockProperties && (
            <div className={styles.menuPanel} role="dialog" aria-label="Ссылка и параметры абзаца">{blockProperties}</div>
          )}
        </div>
      </div>

      <div className={styles.toolGroupEnd}>
        <select aria-label="Стиль документа" title="Стиль документа" disabled={readOnly || !availableStyles}
          value={assignedStyle?.id ?? ''} onChange={(event) => onApplyStyle(event.target.value)}>
          <option value="" disabled>Базовый ГОСТ</option>
          {assignedStyleMissing && <option value={assignedStyle.id}>{assignedStyle.name}</option>}
          {availableStyles?.map((style) => <option key={style.id} value={style.id}>{style.name}</option>)}
        </select>
        {hasStylesError && (
          <button type="button" className={styles.tool} onClick={onReloadStyles}>Повторить загрузку стилей</button>
        )}
        {!readOnly && assignedStyle && (
          <button type="button" className={styles.tool} onClick={() => onApplyStyle(assignedStyle.id)}
            title="Заново применить настройки стиля к документу">
            Применить стиль
          </button>
        )}
        {assignedStyle && (
          <Link className={styles.tool} to={`/app/styles/${assignedStyle.id}`} title="Колонтитулы и номера страниц"
            aria-label="Колонтитулы и номера страниц">
            <SettingsIcon size={16} stroke="currentColor" />
          </Link>
        )}
      </div>
    </div>
  );
}
