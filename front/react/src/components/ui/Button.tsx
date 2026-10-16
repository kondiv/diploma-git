import type { AnchorHTMLAttributes, ReactNode } from 'react';
import { Link } from 'react-router';
import styles from './Button.module.css';

type ButtonSize = 'sm' | 'md' | 'lg';

interface ButtonProps extends AnchorHTMLAttributes<HTMLAnchorElement> {
  children: ReactNode;
  size?: ButtonSize;
}

/** Градиентная кнопка-ссылка (основной CTA лендинга). Внутренние пути открываются без перезагрузки. */
export function Button({ children, size = 'md', className, href, ...rest }: ButtonProps) {
  const combined = [styles.button, 'grad-bg', styles[size], className].filter(Boolean).join(' ');

  if (href?.startsWith('/')) {
    return (
      <Link to={href} className={combined} {...rest}>
        {children}
      </Link>
    );
  }

  return (
    <a href={href} className={combined} {...rest}>
      {children}
    </a>
  );
}
