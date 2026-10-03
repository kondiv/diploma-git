import type { ReactNode } from 'react';
import styles from './DemoNotice.module.css';

interface DemoNoticeProps {
  children?: ReactNode;
}

/**
 * Плашка о том, что раздел работает на локальных демо-данных: соответствующего API
 * в бэкенде ещё нет. Данные не уходят на сервер и видны только в этом браузере.
 */
export function DemoNotice({ children }: DemoNoticeProps) {
  return (
    <div className={styles.notice} role="note">
      <span className={styles.badge}>Демо</span>
      <p className={styles.text}>
        {children ??
          'API для этого раздела ещё не готов. Данные хранятся только в этом браузере и не попадают на сервер.'}
      </p>
    </div>
  );
}
