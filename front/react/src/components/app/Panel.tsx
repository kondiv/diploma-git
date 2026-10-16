import type { ReactNode } from 'react';
import styles from './Panel.module.css';

interface PanelProps {
  title?: ReactNode;
  description?: ReactNode;
  /** Кнопки справа от заголовка. */
  actions?: ReactNode;
  children: ReactNode;
  className?: string;
  /** Красная рамка для опасных действий. */
  tone?: 'default' | 'danger';
}

/** Белая карточка-секция страницы. */
export function Panel({ title, description, actions, children, className, tone = 'default' }: PanelProps) {
  return (
    <section
      className={[styles.panel, tone === 'danger' ? styles.danger : null, className]
        .filter(Boolean)
        .join(' ')}
    >
      {(title || actions) && (
        <header className={styles.header}>
          <div className={styles.heading}>
            {title && <h2 className={styles.title}>{title}</h2>}
            {description && <p className={styles.description}>{description}</p>}
          </div>
          {actions && <div className={styles.actions}>{actions}</div>}
        </header>
      )}
      {children}
    </section>
  );
}
