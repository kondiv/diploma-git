import { useRef, type ChangeEvent, type ReactNode } from 'react';
import { Link } from 'react-router';
import type { DocumentPageSetup, DocumentStyle, ServerBlock, TextAlignment } from '../../api/documents';
import { usePopover } from '../../components/app/usePopover';
import {
  BookmarkIcon,
  BulletListIcon,
  ChevronDownIcon,
  ImageIcon,
  LinkIcon,
  NumberedListIcon,
  OrientationIcon,
  PageBreakIcon,
  SettingsIcon,
  TableIcon,
  TocIcon,
} from '../../components/icons';
import { BLOCK_LABELS } from '../../demo/styleDefaults';
import type { BlockType } from '../../demo/types';
import { SERVER_BLOCK_TYPES } from '../../documents/serverModel';
import { StyleCombobox } from './StyleCombobox';
import styles from './ServerEditorPage.module.css';

interface DocumentToolbarProps {
  readOnly: boolean;
  activeType?: BlockType;
  assignedStyle: DocumentStyle | null;
  /** Редактор назначенного стиля и состояние перехода для возврата в документ. */
  styleHref: string | null;
  styleLinkState: { returnTo: string };
  availableStyles?: DocumentStyle[];
  hasStylesError: boolean;
  /** Ссылка, закладка и параметры списка выбранного абзаца; `null` — курсор не в текстовом абзаце. */
  blockProperties: ReactNode;
  onReloadStyles: () => void;
  onApplyStyle: (id: string) => void;
  onSetType: (type: BlockType) => void;
  onToggleBold: () => void;
  onCommand: (action: string) => void;
  activeChecked?: boolean | null;
  onSetAlignment: (alignment: TextAlignment) => void;
  onInsertImage: (file: File) => void;
  onCreateTable: () => void;
  onInsertObject: (block: ServerBlock) => void;
  onUpdateContents: () => void;
  /** Формат листа, с которого начинается текущий блок; `undefined` — курсор не в блоке. */
  pageSetup: DocumentPageSetup | null | undefined;
  onSetPageSetup: (setup: DocumentPageSetup | null) => void;
}

/** Частые виды абзацев — отдельными кнопками; редкие собраны в меню «Ещё», чтобы панель оставалась компактной. */
const TEXT_BUTTONS: { type: BlockType; glyph: string; label: string }[] = [
  { type: 'body', glyph: 'Т', label: BLOCK_LABELS.body },
  { type: 'structural-heading', glyph: 'АА', label: 'Структурный заголовок: ВВЕДЕНИЕ, ЗАКЛЮЧЕНИЕ' },
  { type: 'heading-1', glyph: 'H1', label: BLOCK_LABELS['heading-1'] },
  { type: 'heading-2', glyph: 'H2', label: BLOCK_LABELS['heading-2'] },
  { type: 'heading-3', glyph: 'H3', label: BLOCK_LABELS['heading-3'] },
  { type: 'heading-4', glyph: 'H4', label: BLOCK_LABELS['heading-4'] },
];
const DEEP_HEADINGS: BlockType[] = ['heading-5', 'heading-6', 'heading-7', 'heading-8', 'heading-9'];
const OTHER_TYPES: BlockType[] = ['figure-caption', 'table-caption', 'note', 'appendix-label', 'appendix-title'];

// Кнопки панели не забирают фокус у абзаца: иначе пропало бы выделение для «Ж» и вида блока.
const keepFocus = (event: { preventDefault: () => void }) => event.preventDefault();

export function DocumentToolbar({
  readOnly, activeType, assignedStyle, styleHref, styleLinkState, availableStyles, hasStylesError, blockProperties, onReloadStyles,
  onApplyStyle, onSetType, onToggleBold, onSetAlignment, onInsertImage, onCreateTable, onInsertObject, onUpdateContents,
  pageSetup, onSetPageSetup, onCommand, activeChecked,
}: DocumentToolbarProps) {
  const { open: pageOpen, toggle: togglePage, close: closePage, ref: pageRef } = usePopover();
  const pageSize = assignedStyle?.definition.layout.page.size === 'A3' ? 'A3' : 'A4';
  const { open: moreOpen, toggle: toggleMore, close: closeMore, ref: moreRef } = usePopover();
  const { open: propertiesOpen, toggle: toggleProperties, ref: propertiesRef } = usePopover();
  const imageInput = useRef<HTMLInputElement>(null);
  const moreTypes = [...DEEP_HEADINGS, ...OTHER_TYPES];
  const moreActive = Boolean(activeType && moreTypes.includes(activeType));
  const assignedStyleMissing = assignedStyle && !availableStyles?.some((style) => style.id === assignedStyle.id);
  const styleChoices = assignedStyleMissing ? [assignedStyle, ...(availableStyles ?? [])] : (availableStyles ?? []);

  const handleImageChange = (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    if (file) onInsertImage(file);
    event.target.value = '';
  };

  // Повторное нажатие возвращает абзац к обычному тексту.
  const toggleType = (type: BlockType) => onSetType(type);

  const typeButton = (type: BlockType, label: string, content: ReactNode) => {
    const supported = SERVER_BLOCK_TYPES.has(type);
    return (
      <button key={type} type="button"
        className={activeType === type ? styles.toolActive : styles.tool}
        onMouseDown={keepFocus}
        onClick={() => toggleType(type)}
        aria-pressed={activeType === type}
        aria-label={label}
        disabled={readOnly || !supported}
        title={supported ? label : 'Этот вид блока пока не поддерживается.'}
      >
        {content}
      </button>
    );
  };

  const insertButton = (label: string, content: ReactNode, onClick: () => void) => (
    <button type="button" className={styles.tool} disabled={readOnly} title={label} aria-label={label}
      onMouseDown={keepFocus} onClick={onClick}>
      {content}
    </button>
  );

  return (
    <div className={styles.toolbar} role="toolbar" aria-label="Оформление абзаца">
      <div className={styles.toolGroup} role="group" aria-label="Текст и заголовки">
        {TEXT_BUTTONS.map(({ type, glyph, label }) =>
          typeButton(type, label, <span className={styles.toolGlyph}>{glyph}</span>))}
        <div className={styles.menuWrap} ref={moreRef}>
          <button type="button" className={moreOpen || moreActive ? styles.toolActive : styles.tool} disabled={readOnly}
            title="Другие виды абзаца" aria-haspopup="menu" aria-expanded={moreOpen}
            onMouseDown={keepFocus} onClick={toggleMore}>
            <span className={styles.toolGlyph}>Ещё</span> <ChevronDownIcon size={13} stroke="currentColor" />
          </button>
          {moreOpen && (
            <div className={styles.menu} role="menu">
              {moreTypes.map((type) => (
                <button key={type} type="button" role="menuitem" aria-current={activeType === type || undefined}
                  className={activeType === type ? styles.menuItemActive : styles.menuItem}
                  onMouseDown={keepFocus}
                  onClick={() => { toggleType(type); closeMore(); }}>
                  {BLOCK_LABELS[type]}
                </button>
              ))}
            </div>
          )}
        </div>
      </div>

      <div className={styles.toolGroup}>
        <button type="button" className={styles.tool} disabled={readOnly}
          title="Жирный (Ctrl+B)" aria-label="Жирный"
          onMouseDown={keepFocus} onClick={onToggleBold}>
          <strong className={styles.boldGlyph}>Ж</strong>
        </button>
      </div>

      <div className={styles.toolGroup} role="group" aria-label="Выравнивание">
        <select aria-label="Выравнивание абзаца" disabled={readOnly || !activeType} defaultValue=""
          onChange={event => {
            onSetAlignment(event.target.value as TextAlignment);
            event.target.value = '';
          }}>
          <option value="" disabled>Выравнивание</option>
          <option value="Left">Слева</option>
          <option value="Center">По центру</option>
          <option value="Right">Справа</option>
          <option value="Justify">По ширине</option>
        </select>
      </div>

      <div className={styles.toolGroup} role="group" aria-label="Списки">
        {typeButton('numbered-list', BLOCK_LABELS['numbered-list'], <NumberedListIcon size={17} stroke="currentColor" />)}
        {typeButton('unordered-list', BLOCK_LABELS['unordered-list'], <BulletListIcon size={17} stroke="currentColor" />)}
        {typeButton('lettered-list', BLOCK_LABELS['lettered-list'], <span className={styles.toolGlyph}>а)</span>)}
        {typeButton('bibliography-item', BLOCK_LABELS['bibliography-item'], <BookmarkIcon size={16} stroke="currentColor" />)}
        <button type="button" className={activeChecked != null ? styles.toolActive : styles.tool}
          disabled={readOnly || !activeType} aria-label="Контрольный список" aria-pressed={activeChecked != null}
          onMouseDown={keepFocus} onClick={() => onCommand('ToggleChecklist')}>☐</button>
        {activeChecked != null && (
          <button type="button" className={styles.tool} disabled={readOnly}
            aria-label={activeChecked ? 'Снять отметку' : 'Отметить выполненным'}
            onMouseDown={keepFocus} onClick={() => onCommand('ToggleChecked')}>✓</button>
        )}
        <button type="button" className={styles.tool} disabled={readOnly || !activeType?.endsWith('-list')}
          aria-label="Повысить уровень списка" title="Повысить уровень списка (Shift+Tab)"
          onMouseDown={keepFocus} onClick={() => onCommand('Outdent')}>←</button>
        <button type="button" className={styles.tool} disabled={readOnly || !activeType?.endsWith('-list')}
          aria-label="Создать подпункт" title="Создать подпункт (Tab)"
          onMouseDown={keepFocus} onClick={() => onCommand('Indent')}>→</button>
      </div>

      <div className={styles.toolGroup} role="group" aria-label="Вставка">
        <button type="button" className={styles.tool} disabled={readOnly} title="Изображение" aria-label="Изображение"
          onMouseDown={keepFocus} onClick={() => imageInput.current?.click()}>
          <ImageIcon size={17} stroke="currentColor" />
        </button>
        <input ref={imageInput} type="file" accept="image/png,image/jpeg" tabIndex={-1} aria-hidden="true" onChange={handleImageChange} />
        {insertButton('Таблица', <TableIcon size={17} stroke="currentColor" />, onCreateTable)}
        {insertButton('Сноска', <span className={styles.toolGlyph}>x<sup>1</sup></span>,
          () => onInsertObject({ type: 'Footnote', text: 'Текст сноски' }))}
        {insertButton('Ссылка на источник', <BookmarkIcon size={17} stroke="currentColor" />,
          () => onCommand('PickSource'))}
        {insertButton('Оглавление', <TocIcon size={17} stroke="currentColor" />, onUpdateContents)}
        {insertButton('Разрыв страницы', <PageBreakIcon size={17} stroke="currentColor" />,
          () => onInsertObject({ type: 'PageBreak', text: '' }))}
        <div className={styles.menuWrap} ref={pageRef}>
          <button type="button" className={pageOpen || pageSetup ? styles.toolActive : styles.tool}
            disabled={readOnly || pageSetup === undefined} aria-haspopup="menu" aria-expanded={pageOpen}
            aria-label="Ориентация страницы"
            title={pageSetup === undefined ? 'Поставьте курсор в абзац, с которого сменится ориентация' : 'Ориентация страницы'}
            onMouseDown={keepFocus} onClick={togglePage}>
            <OrientationIcon size={17} stroke="currentColor" /> <ChevronDownIcon size={13} stroke="currentColor" />
          </button>
          {pageOpen && (
            <div className={styles.menu} role="menu">
              <span className={styles.menuHint}>С этого абзаца — новый лист:</span>
              {(['A4', 'A3'] as const).map(size => (
                <button key={size} type="button" role="menuitem" className={styles.menuItem}
                  onMouseDown={keepFocus}
                  onClick={() => { onSetPageSetup({ size, orientation: pageSetup?.orientation ?? 'Portrait' }); closePage(); }}>
                  Формат {size}
                </button>
              ))}
              {(['Portrait', 'Landscape'] as const).map((orientation) => (
                <button key={orientation} type="button" role="menuitem"
                  className={pageSetup?.orientation === orientation ? styles.menuItemActive : styles.menuItem}
                  onMouseDown={keepFocus}
                  onClick={() => { onSetPageSetup({ size: pageSetup?.size ?? pageSize, orientation }); closePage(); }}>
                  {orientation === 'Portrait' ? 'Книжная' : 'Альбомная'}
                </button>
              ))}
              {pageSetup && (
                <button type="button" role="menuitem" className={styles.menuItem} onMouseDown={keepFocus}
                  onClick={() => { onSetPageSetup(null); closePage(); }}>
                  Убрать смену ориентации
                </button>
              )}
            </div>
          )}
        </div>
        <div className={styles.menuWrap} ref={propertiesRef}>
          <button type="button" className={propertiesOpen ? styles.toolActive : styles.tool}
            disabled={readOnly || !blockProperties} aria-haspopup="dialog" aria-expanded={propertiesOpen}
            aria-label="Ссылка, закладка и параметры списка"
            title={blockProperties ? 'Ссылка, закладка и параметры списка' : 'Поставьте курсор в абзац'}
            onMouseDown={keepFocus} onClick={toggleProperties}>
            <LinkIcon size={16} stroke="currentColor" /> <ChevronDownIcon size={13} stroke="currentColor" />
          </button>
          {propertiesOpen && blockProperties && (
            <div className={styles.menuPanel} role="dialog" aria-label="Ссылка и параметры абзаца">{blockProperties}</div>
          )}
        </div>
      </div>

      <div className={styles.toolGroupEnd}>
        <StyleCombobox styleList={styleChoices} current={assignedStyle} disabled={readOnly || !availableStyles}
          onSelect={onApplyStyle} />
        {hasStylesError && (
          <button type="button" className={styles.tool} onClick={onReloadStyles}>Повторить загрузку стилей</button>
        )}
        {styleHref && (
          <Link className={styles.tool} to={styleHref} state={styleLinkState} title="Колонтитулы и номера страниц"
            aria-label="Колонтитулы и номера страниц">
            <SettingsIcon size={16} stroke="currentColor" />
          </Link>
        )}
      </div>
    </div>
  );
}
