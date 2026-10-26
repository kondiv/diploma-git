// Показывает доступные команды редактирования и форматирования документа.
import type { ChangeEvent, ReactNode } from 'react';
import { Link } from 'react-router';
import type { DocumentStyle, ServerBlock } from '../../api/documents';
import { AppButton } from '../../components/app/AppButton';
import { BookmarkIcon, BulletListIcon, ImageIcon, NumberedListIcon } from '../../components/icons';
import { BLOCK_LABELS } from '../../demo/styleDefaults';
import type { BlockType } from '../../demo/types';
import { SERVER_BLOCK_TYPES } from '../../documents/serverModel';
import { OBJECT_TYPES } from './DocumentObject';
import styles from './ServerEditorPage.module.css';

interface DocumentToolbarProps {
  readOnly: boolean;
  imported?: boolean;
  activeType?: BlockType;
  assignedStyle: DocumentStyle | null;
  availableStyles?: DocumentStyle[];
  hasStylesError: boolean;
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

export function DocumentToolbar({
  readOnly,
  imported = false,
  activeType,
  assignedStyle,
  availableStyles,
  hasStylesError,
  onReloadStyles,
  onApplyStyle,
  onSetType,
  onToggleBold,
  onInsertImage,
  onCreateTable,
  onInsertObject,
  onUpdateContents,
}: DocumentToolbarProps) {
  const blockOptions = Object.entries(BLOCK_LABELS).filter(([type]) =>
    isAvailableTextBlock(type, assignedStyle),
  );
  const assignedStyleMissing =
    assignedStyle && !availableStyles?.some((style) => style.id === assignedStyle.id);

  const handleImageChange = (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    if (file) onInsertImage(file);
    event.target.value = '';
  };

  const toolButton = (type: BlockType, label: string, icon?: ReactNode) => {
    const supported = SERVER_BLOCK_TYPES.has(type);
    return (
      <button
        key={type}
        type="button"
        className={activeType === type ? styles.toolActive : styles.tool}
        onMouseDown={(event) => event.preventDefault()}
        onClick={() => onSetType(type)}
        aria-pressed={activeType === type}
        disabled={readOnly || !supported}
        title={supported ? undefined : 'Этот вид блока пока не поддерживается.'}
      >
        {icon}
        {label}
      </button>
    );
  };

  return (
    <div className={styles.toolbar} role="toolbar" aria-label="Оформление абзаца">
      <button
        type="button"
        className={styles.tool}
        disabled={readOnly}
        title="Жирный (Ctrl+B)"
        aria-label="Жирный"
        onMouseDown={(event) => event.preventDefault()}
        onClick={onToggleBold}
      >
        <strong>Ж</strong>
      </button>
      <label>
        Стиль документа
        <select
          aria-label="Стиль документа"
          disabled={readOnly || imported || !availableStyles}
          value={assignedStyle?.id ?? ''}
          onChange={(event) => onApplyStyle(event.target.value)}
        >
          <option value="" disabled>
            {imported ? 'Исходное оформление DOCX' : 'Базовый ГОСТ'}
          </option>
          {assignedStyleMissing && <option value={assignedStyle.id}>{assignedStyle.name}</option>}
          {availableStyles?.map((style) => (
            <option key={style.id} value={style.id}>
              {style.name}
            </option>
          ))}
        </select>
      </label>
      {!readOnly && !imported && assignedStyle && (
        <AppButton size="sm" onClick={() => onApplyStyle(assignedStyle.id)}>
          Применить настройки стиля
        </AppButton>
      )}
      {hasStylesError && (
        <button type="button" onClick={onReloadStyles}>
          Повторить загрузку стилей
        </button>
      )}
      <select
        aria-label="Вид блока"
        disabled={readOnly}
        value={activeType ?? 'body'}
        onChange={(event) => onSetType(event.target.value as BlockType)}
      >
        {blockOptions.map(([type, label]) => (
          <option key={type} value={type}>
            {label}
          </option>
        ))}
      </select>
      <div className={styles.toolGroup}>
        {toolButton('heading-1', BLOCK_LABELS['heading-1'])}
        {toolButton('heading-2', BLOCK_LABELS['heading-2'])}
        {toolButton('heading-3', BLOCK_LABELS['heading-3'])}
        {toolButton('body', BLOCK_LABELS.body)}
      </div>
      <div className={styles.toolGroup}>
        {toolButton(
          'numbered-list',
          BLOCK_LABELS['numbered-list'],
          <NumberedListIcon size={17} stroke="currentColor" />,
        )}
        {toolButton(
          'unordered-list',
          BLOCK_LABELS['unordered-list'],
          <BulletListIcon size={17} stroke="currentColor" />,
        )}
      </div>
      <div className={styles.toolGroup}>
        {toolButton(
          'bibliography-item',
          BLOCK_LABELS['bibliography-item'],
          <BookmarkIcon size={16} stroke="currentColor" />,
        )}
        <label className={styles.tool}>
          <ImageIcon size={17} stroke="currentColor" /> Изображение
          <input
            type="file"
            accept="image/png,image/jpeg"
            disabled={readOnly || imported}
            style={{ maxWidth: 180 }}
            onChange={handleImageChange}
          />
        </label>
        <button type="button" disabled={readOnly || imported} onClick={onCreateTable}>
          Таблица
        </button>
        <button
          type="button"
          disabled={readOnly || imported}
          onClick={() => onInsertObject({ type: 'Footnote', text: 'Текст сноски' })}
        >
          Сноска
        </button>
        <button type="button" disabled={readOnly || imported} onClick={onUpdateContents}>
          Добавить / обновить оглавление
        </button>
        <button
          type="button"
          disabled={readOnly}
          onClick={() => onInsertObject({ type: 'PageBreak', text: '' })}
        >
          Разрыв страницы
        </button>
        {assignedStyle && <Link to={`/app/styles/${assignedStyle.id}`}>Колонтитулы и номера страниц</Link>}
      </div>
    </div>
  );
}
