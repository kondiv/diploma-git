import { useId, useRef, useState, type KeyboardEvent } from 'react';
import type { DocumentStyle } from '../../api/documents';
import { ChevronDownIcon } from '../../components/icons';
import styles from './ServerEditorPage.module.css';

const kindLabel = (style: DocumentStyle) => (style.isSystem ? 'Системный' : style.groupId ? 'Группа' : 'Личный');

/**
 * Выбор стиля документа с поиском: поле показывает назначенный стиль, ввод фильтрует список.
 * Выбор сразу применяет стиль к документу.
 */
export function StyleCombobox({ styleList, current, disabled, onSelect }: {
  styleList: DocumentStyle[];
  current: DocumentStyle | null;
  disabled: boolean;
  onSelect: (id: string) => void;
}) {
  const listId = useId();
  const input = useRef<HTMLInputElement>(null);
  const [open, setOpen] = useState(false);
  const [query, setQuery] = useState('');
  const [highlighted, setHighlighted] = useState(0);
  const needle = query.trim().toLocaleLowerCase('ru');
  const matches = styleList.filter((style) => style.name.toLocaleLowerCase('ru').includes(needle));

  const close = () => {
    setOpen(false);
    setQuery('');
  };
  const choose = (style: DocumentStyle) => {
    close();
    input.current?.blur();
    if (style.id !== current?.id) onSelect(style.id);
  };
  const handleKey = (event: KeyboardEvent<HTMLInputElement>) => {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      if (!open) setOpen(true);
      const step = event.key === 'ArrowDown' ? 1 : -1;
      setHighlighted((index) => (matches.length ? (index + step + matches.length) % matches.length : 0));
    } else if (event.key === 'Enter') {
      event.preventDefault();
      if (open && matches[highlighted]) choose(matches[highlighted]);
    } else if (event.key === 'Escape') {
      close();
      input.current?.blur();
    }
  };

  return (
    <div className={styles.combo}>
      <input
        ref={input}
        className={styles.comboInput}
        role="combobox"
        aria-label="Стиль документа: поиск и выбор"
        aria-expanded={open}
        aria-controls={listId}
        aria-autocomplete="list"
        aria-activedescendant={open && matches[highlighted] ? `${listId}-${highlighted}` : undefined}
        title="Стиль документа"
        disabled={disabled}
        placeholder={current?.name ?? 'Поиск стиля'}
        value={open ? query : (current?.name ?? '')}
        onFocus={() => { setOpen(true); setQuery(''); setHighlighted(0); }}
        onBlur={close}
        onChange={(event) => { setQuery(event.target.value); setHighlighted(0); setOpen(true); }}
        onKeyDown={handleKey}
      />
      <ChevronDownIcon size={13} stroke="currentColor" className={styles.comboChevron} aria-hidden="true" />
      {open && (
        <ul id={listId} className={`${styles.menu} ${styles.menuEnd} ${styles.comboList}`} role="listbox" aria-label="Стили">
          {matches.length === 0 && <li className={styles.comboEmpty}>Ничего не найдено</li>}
          {matches.map((style, index) => (
            <li
              key={style.id}
              id={`${listId}-${index}`}
              role="option"
              aria-selected={style.id === current?.id}
              className={index === highlighted ? styles.menuItemActive : styles.menuItem}
              // Не даём полю потерять фокус раньше, чем сработает выбор.
              onMouseDown={(event) => event.preventDefault()}
              onMouseEnter={() => setHighlighted(index)}
              onClick={() => choose(style)}
            >
              <span className={styles.comboName}>{style.name}</span>
              <span className={styles.comboKind}>{style.id === current?.id ? 'Текущий' : kindLabel(style)}</span>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
