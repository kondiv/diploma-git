import type { ReactNode } from 'react';
import styles from './Eyebrow.module.css';

interface EyebrowProps {
  children: ReactNode;
  /** Вариант для тёмных секций. */
  onDark?: boolean;
}

/** Маленькая подпись капителью над заголовком. */
export function Eyebrow({ children, onDark = false }: EyebrowProps) {
  return <span className={onDark ? styles.dark : styles.light}>{children}</span>;
}
