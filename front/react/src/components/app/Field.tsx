import {
  useId,
  type InputHTMLAttributes,
  type ReactNode,
  type SelectHTMLAttributes,
  type TextareaHTMLAttributes,
} from 'react';
import { CheckIcon } from '../icons';
import styles from './Field.module.css';

interface FieldProps {
  label: ReactNode;
  hint?: ReactNode;
  error?: string | null;
  /** Текущая длина и максимум — показывает счётчик символов. */
  counter?: { value: number; max: number };
  children: (id: string, describedBy: string | undefined) => ReactNode;
  className?: string;
}

/** Обёртка поля формы: подпись, подсказка, ошибка и связи для доступности. */
export function Field({ label, hint, error, counter, children, className }: FieldProps) {
  const id = useId();
  const hintId = `${id}-hint`;
  const errorId = `${id}-error`;
  const describedBy = [hint ? hintId : null, error ? errorId : null].filter(Boolean).join(' ') || undefined;

  return (
    <div className={[styles.field, className].filter(Boolean).join(' ')}>
      <div className={styles.labelRow}>
        <label htmlFor={id} className={styles.label}>
          {label}
        </label>
        {counter && (
          <span className={counter.value > counter.max ? styles.counterOver : styles.counter}>
            {counter.value}/{counter.max}
          </span>
        )}
      </div>
      {children(id, describedBy)}
      {error ? (
        <p id={errorId} className={styles.error} role="alert">
          {error}
        </p>
      ) : (
        hint && (
          <p id={hintId} className={styles.hint}>
            {hint}
          </p>
        )
      )}
    </div>
  );
}

type InputProps = InputHTMLAttributes<HTMLInputElement> & { invalid?: boolean };

export function TextInput({ invalid, className, ...rest }: InputProps) {
  return (
    <input
      className={[styles.input, invalid ? styles.invalid : null, className].filter(Boolean).join(' ')}
      aria-invalid={invalid || undefined}
      {...rest}
    />
  );
}

type TextAreaProps = TextareaHTMLAttributes<HTMLTextAreaElement> & { invalid?: boolean };

export function TextArea({ invalid, className, ...rest }: TextAreaProps) {
  return (
    <textarea
      className={[styles.input, styles.textarea, invalid ? styles.invalid : null, className]
        .filter(Boolean)
        .join(' ')}
      aria-invalid={invalid || undefined}
      {...rest}
    />
  );
}

export function Select({ className, children, ...rest }: SelectHTMLAttributes<HTMLSelectElement>) {
  return (
    <select className={[styles.input, styles.select, className].filter(Boolean).join(' ')} {...rest}>
      {children}
    </select>
  );
}

interface CheckboxProps extends Omit<InputHTMLAttributes<HTMLInputElement>, 'type'> {
  label: ReactNode;
  description?: ReactNode;
}

/** Чекбокс в фирменном стиле (как в окне согласия). */
export function Checkbox({ label, description, className, ...rest }: CheckboxProps) {
  return (
    <label
      className={[styles.checkbox, rest.disabled ? styles.disabled : null, className]
        .filter(Boolean)
        .join(' ')}
    >
      <input type="checkbox" className={styles.checkboxInput} {...rest} />
      <span className={styles.checkboxBox} aria-hidden="true">
        <CheckIcon size={12} stroke="#FFFFFF" strokeWidth={3} />
      </span>
      <span className={styles.checkboxText}>
        <span className={styles.checkboxLabel}>{label}</span>
        {description && <span className={styles.checkboxDescription}>{description}</span>}
      </span>
    </label>
  );
}

interface SwitchProps {
  checked: boolean;
  onChange: (checked: boolean) => void;
  label: ReactNode;
  description?: ReactNode;
  disabled?: boolean;
}

/** Переключатель настройки с немедленным применением. */
export function Switch({ checked, onChange, label, description, disabled }: SwitchProps) {
  const id = useId();
  return (
    <div className={[styles.switchRow, disabled ? styles.disabled : null].filter(Boolean).join(' ')}>
      <span className={styles.checkboxText}>
        <label htmlFor={id} className={styles.checkboxLabel}>
          {label}
        </label>
        {description && <span className={styles.checkboxDescription}>{description}</span>}
      </span>
      <button
        id={id}
        type="button"
        role="switch"
        aria-checked={checked}
        className={checked ? styles.switchOn : styles.switch}
        onClick={() => onChange(!checked)}
        disabled={disabled}
      >
        <span className={styles.switchThumb} />
      </button>
    </div>
  );
}
