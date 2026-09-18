import type { ReactNode } from 'react';
import styles from './Pill.module.css';

type PillVariant = 'violet' | 'gradient' | 'outline' | 'success' | 'darkViolet';

interface PillProps {
  children: ReactNode;
  variant?: PillVariant;
  className?: string;
}

/** Скруглённая метка/тег. */
export function Pill({ children, variant = 'violet', className }: PillProps) {
  const combined = [styles.pill, styles[variant], variant === 'gradient' ? 'grad-bg' : null, className]
    .filter(Boolean)
    .join(' ');
  return <span className={combined}>{children}</span>;
}
