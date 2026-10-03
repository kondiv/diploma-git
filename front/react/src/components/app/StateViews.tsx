import type { ReactNode } from 'react';
import { errorMessage } from '../../api/client';
import { AppButton } from './AppButton';
import { Spinner } from './Spinner';
import styles from './StateViews.module.css';

export function LoadingState({ label = 'Загрузка…' }: { label?: string }) {
  return (
    <div className={styles.state}>
      <Spinner size={28} label={label} />
      <p className={styles.description}>{label}</p>
    </div>
  );
}

interface ErrorStateProps {
  error: unknown;
  title?: string;
  onRetry?: () => void;
}

export function ErrorState({ error, title = 'Не удалось загрузить данные', onRetry }: ErrorStateProps) {
  return (
    <div className={styles.state} role="alert">
      <span className={styles.errorIcon} aria-hidden="true">
        !
      </span>
      <h2 className={styles.title}>{title}</h2>
      <p className={styles.description}>{errorMessage(error)}</p>
      {onRetry && (
        <AppButton onClick={onRetry} size="sm">
          Повторить
        </AppButton>
      )}
    </div>
  );
}

interface EmptyStateProps {
  icon?: ReactNode;
  title: string;
  description?: ReactNode;
  action?: ReactNode;
}

export function EmptyState({ icon, title, description, action }: EmptyStateProps) {
  return (
    <div className={`${styles.state} ${styles.empty}`}>
      {icon && <span className={`${styles.icon} grad-bg`}>{icon}</span>}
      <h2 className={styles.title}>{title}</h2>
      {description && <p className={styles.description}>{description}</p>}
      {action}
    </div>
  );
}
