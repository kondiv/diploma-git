import { CheckIcon, CrossIcon } from '../icons';
import styles from './CheckList.module.css';

type CheckListTone = 'light' | 'dark' | 'muted' | 'ink';

interface CheckListProps {
  items: readonly string[];
  /** `cross` — серые крестики (колонка «Без BranchEd»). */
  marker?: 'check' | 'cross';
  /** Цвет текста пунктов. */
  tone?: CheckListTone;
  gap?: number;
  fontSize?: number;
  iconSize?: number;
}

/** Список пунктов с иконкой-маркером перед каждым. */
export function CheckList({
  items,
  marker = 'check',
  tone = 'light',
  gap = 13,
  fontSize = 15,
  iconSize = 17,
}: CheckListProps) {
  return (
    <ul className={styles.list} style={{ gap }}>
      {items.map((item) => (
        <li key={item} className={styles.item}>
          {marker === 'cross' ? (
            <CrossIcon
              size={iconSize}
              stroke="var(--icon-neutral)"
              strokeWidth={2.2}
              className={styles.icon}
            />
          ) : (
            <CheckIcon size={iconSize} strokeWidth={2.2} className={styles.icon} />
          )}
          <p className={styles[tone]} style={{ fontSize }}>
            {item}
          </p>
        </li>
      ))}
    </ul>
  );
}
