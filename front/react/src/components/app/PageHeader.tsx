import type { ReactNode } from 'react';
import { Link } from 'react-router';
import { ArrowRightIcon } from '../icons';
import styles from './PageHeader.module.css';

interface PageHeaderProps {
  title: ReactNode;
  eyebrow?: ReactNode;
  description?: ReactNode;
  actions?: ReactNode;
  back?: { to: string; label: string };
}

/** Заголовок страницы приложения в стиле секций лендинга. */
export function PageHeader({ title, eyebrow, description, actions, back }: PageHeaderProps) {
  return (
    <header className={styles.header}>
      <div className={styles.lead}>
        {/* Крупная круглая кнопка слева от заголовка; куда ведёт — в подсказке и для экранного диктора. */}
        {back && (
          <Link to={back.to} className={eyebrow ? `${styles.back} ${styles.backWithEyebrow}` : styles.back}
            aria-label={`Назад: ${back.label}`} title={back.label}>
            <ArrowRightIcon size={20} stroke="currentColor" className={styles.backIcon} />
          </Link>
        )}
        <div className={styles.text}>
          {eyebrow && <span className={styles.eyebrow}>{eyebrow}</span>}
          <h1 className={styles.title}>{title}</h1>
          {description && <p className={styles.description}>{description}</p>}
        </div>
      </div>
      {actions && <div className={styles.actions}>{actions}</div>}
    </header>
  );
}
