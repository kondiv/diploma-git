import type { ReactNode } from 'react';
import logo from '../../assets/logo-240.png';
import { Spinner } from './Spinner';
import styles from './FullPageMessage.module.css';

interface FullPageMessageProps {
  title: string;
  description?: string;
  loading?: boolean;
  /** Кнопки и ссылки под сообщением. */
  children?: ReactNode;
}

/** Экран на всю страницу: загрузка, вход, ошибки до появления оболочки приложения. */
export function FullPageMessage({ title, description, loading = false, children }: FullPageMessageProps) {
  return (
    <main className={`${styles.page} dot-light`}>
      <div className={styles.card}>
        <img src={logo} alt="" className={styles.logo} />
        <h1 className={styles.title}>{title}</h1>
        {description && <p className={styles.description}>{description}</p>}
        {loading && <Spinner size={28} label={title} />}
        {children && <div className={styles.actions}>{children}</div>}
      </div>
    </main>
  );
}
