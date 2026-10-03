import type { ReactNode } from 'react';
import styles from './Badge.module.css';

export type BadgeTone = 'violet' | 'blue' | 'neutral' | 'success' | 'warning' | 'danger' | 'gradient';

interface BadgeProps {
  children: ReactNode;
  tone?: BadgeTone;
  className?: string;
}

/** Небольшая метка: роль, статус, пометка «демо». */
export function Badge({ children, tone = 'neutral', className }: BadgeProps) {
  return (
    <span
      className={[styles.badge, styles[tone], tone === 'gradient' ? 'grad-bg' : null, className]
        .filter(Boolean)
        .join(' ')}
    >
      {children}
    </span>
  );
}
