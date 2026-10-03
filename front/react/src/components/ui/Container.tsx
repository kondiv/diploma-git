import type { CSSProperties, ReactNode } from 'react';
import styles from './Container.module.css';

interface ContainerProps {
  children: ReactNode;
  /** Максимальная ширина; по умолчанию 1200px из токенов. */
  maxWidth?: number;
  className?: string;
  style?: CSSProperties;
}

export function Container({ children, maxWidth, className, style }: ContainerProps) {
  const combined = [styles.container, className].filter(Boolean).join(' ');
  return (
    <div className={combined} style={maxWidth ? { ...style, maxWidth } : style}>
      {children}
    </div>
  );
}
