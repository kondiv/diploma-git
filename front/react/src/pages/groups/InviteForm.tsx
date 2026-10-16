import { useState } from 'react';
import { errorMessage } from '../../api/client';
import { AppButton } from '../../components/app/AppButton';
import { Field, Select, TextInput } from '../../components/app/Field';
import { DEFAULT_LIFETIME, LIFETIME_OPTIONS, lifetimeFromValue, validateEmail, type LifetimeValue } from './invitations';
import styles from './InviteForm.module.css';

interface InviteFormProps {
  /** Отправляет приглашение (или добавляет адрес в список). Ошибка показывается под полем. */
  onInvite: (email: string, lifetime: number | null) => void | Promise<void>;
  actionLabel?: string;
  disabled?: boolean;
  hint?: string;
}

/** Приглашение по email со сроком действия. Вступление — только после принятия адресатом. */
export function InviteForm({
  onInvite,
  actionLabel = 'Пригласить',
  disabled = false,
  hint = 'Адресат увидит приглашение после входа с этим подтверждённым email. Письма не отправляются.',
}: InviteFormProps) {
  const [email, setEmail] = useState('');
  const [lifetime, setLifetime] = useState<LifetimeValue>(DEFAULT_LIFETIME);
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);

  const submit = async () => {
    const validation = validateEmail(email);
    if (validation) {
      setError(validation);
      return;
    }
    setPending(true);
    setError(null);
    try {
      await onInvite(email.trim(), lifetimeFromValue(lifetime));
      setEmail('');
    } catch (reason) {
      setError(errorMessage(reason));
    } finally {
      setPending(false);
    }
  };

  return (
    <div className={styles.form}>
      <Field label="Email" hint={hint} error={error}>
        {(id, describedBy) => (
          <div className={styles.row}>
            <TextInput
              id={id}
              type="email"
              aria-describedby={describedBy}
              value={email}
              onChange={(event) => {
                setEmail(event.target.value);
                setError(null);
              }}
              onKeyDown={(event) => {
                // Форма может быть вложена в другую форму (создание группы), поэтому Enter обрабатываем сами.
                if (event.key === 'Enter') {
                  event.preventDefault();
                  void submit();
                }
              }}
              placeholder="student@example.com"
              disabled={disabled}
              invalid={Boolean(error)}
              autoComplete="off"
              spellCheck={false}
            />
            <Select
              className={styles.lifetime}
              value={lifetime}
              onChange={(event) => setLifetime(event.target.value as LifetimeValue)}
              disabled={disabled}
              aria-label="Срок действия приглашения"
            >
              {LIFETIME_OPTIONS.map((option) => (
                <option key={option.value} value={option.value}>
                  {option.label}
                </option>
              ))}
            </Select>
            <AppButton onClick={() => void submit()} disabled={disabled || !email.trim()} loading={pending}>
              {actionLabel}
            </AppButton>
          </div>
        )}
      </Field>
    </div>
  );
}
