import type { ButtonHTMLAttributes, ReactNode } from 'react';
import { Link } from 'react-router';
import { Spinner } from './Spinner';
import styles from './AppButton.module.css';

type Variant = 'primary' | 'secondary' | 'ghost' | 'danger';
type Size = 'sm' | 'md';

interface CommonProps {
  children: ReactNode;
  variant?: Variant;
  size?: Size;
  /** Иконка слева от текста. */
  icon?: ReactNode;
  className?: string;
  'aria-label'?: string;
}

interface ButtonProps
  extends CommonProps, Omit<ButtonHTMLAttributes<HTMLButtonElement>, 'className' | 'children'> {
  to?: undefined;
  loading?: boolean;
}

interface LinkProps extends CommonProps {
  /** Внутренний маршрут — кнопка рендерится ссылкой. */
  to: string;
  title?: string;
  /** Состояние перехода (например, `returnTo` для кнопки «назад» на следующей странице). */
  state?: unknown;
}

function classNames({ variant = 'secondary', size = 'md', className }: CommonProps) {
  return [styles.button, styles[variant], styles[size], variant === 'primary' ? 'grad-bg' : null, className]
    .filter(Boolean)
    .join(' ');
}

/** Кнопка интерфейса приложения. С `to` становится ссылкой react-router. */
export function AppButton(props: ButtonProps | LinkProps) {
  if (props.to !== undefined) {
    const { to, children, icon, title, state, 'aria-label': ariaLabel } = props;
    return (
      <Link to={to} state={state} className={classNames(props)} title={title} aria-label={ariaLabel}>
        {icon}
        {children}
      </Link>
    );
  }

  const {
    children,
    icon,
    loading = false,
    variant,
    size,
    className,
    disabled,
    type = 'button',
    ...rest
  } = props;
  return (
    <button
      type={type}
      className={classNames({ children, variant, size, className })}
      disabled={disabled || loading}
      aria-busy={loading || undefined}
      {...rest}
    >
      {loading ? <Spinner size={16} /> : icon}
      {children}
    </button>
  );
}
