import type { AnchorHTMLAttributes, ReactNode } from 'react';
import styles from './Button.module.css';

type ButtonSize = 'sm' | 'md' | 'lg';

interface ButtonProps extends AnchorHTMLAttributes<HTMLAnchorElement> {
  children: ReactNode;
  size?: ButtonSize;
}

/** Градиентная кнопка-ссылка (основной CTA лендинга). */
export function Button({ children, size = 'md', className, ...rest }: ButtonProps) {
  const combined = [styles.button, 'grad-bg', styles[size], className].filter(Boolean).join(' ');
  return (
    <a className={combined} {...rest}>
      {children}
    </a>
  );
}
