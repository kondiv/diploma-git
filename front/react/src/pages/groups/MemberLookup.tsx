import { useState } from 'react';
import { ApiError, errorMessage } from '../../api/client';
import type { PublicUser } from '../../api/types';
import { usersApi } from '../../api/users';
import { AppButton } from '../../components/app/AppButton';
import { Avatar } from '../../components/app/Avatar';
import { Field, TextInput } from '../../components/app/Field';
import styles from './MemberLookup.module.css';

const UUID_PATTERN = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

interface MemberLookupProps {
  /** Пользователи, которых уже нельзя добавить (участники или выбранные). */
  excludedIds: string[];
  disabled?: boolean;
  disabledReason?: string;
  onSelect: (user: PublicUser) => void | Promise<void>;
  actionLabel?: string;
}

/**
 * Поиск пользователя по ID. API поиска по имени или email пока нет, поэтому участник
 * сообщает свой ID со страницы профиля, а здесь мы проверяем его через публичный профиль.
 */
export function MemberLookup({
  excludedIds,
  disabled = false,
  disabledReason,
  onSelect,
  actionLabel = 'Добавить',
}: MemberLookupProps) {
  const [value, setValue] = useState('');
  const [found, setFound] = useState<PublicUser | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);

  const lookup = async () => {
    const id = value.trim();
    setFound(null);
    if (!UUID_PATTERN.test(id)) {
      setError('Это не похоже на ID пользователя. Он выглядит так: 0192f4a1-…');
      return;
    }
    if (excludedIds.includes(id.toLowerCase())) {
      setError('Этот пользователь уже в списке.');
      return;
    }
    setPending(true);
    setError(null);
    try {
      setFound(await usersApi.getById(id));
    } catch (reason) {
      setError(
        reason instanceof ApiError && reason.status === 404
          ? 'Пользователь с таким ID не найден.'
          : errorMessage(reason),
      );
    } finally {
      setPending(false);
    }
  };

  const confirm = async () => {
    if (!found) return;
    setPending(true);
    try {
      await onSelect(found);
      setFound(null);
      setValue('');
    } catch (reason) {
      setError(errorMessage(reason));
    } finally {
      setPending(false);
    }
  };

  return (
    <div className={styles.lookup}>
      <Field
        label="ID пользователя"
        hint={disabled ? disabledReason : 'Участник найдёт свой ID в профиле: меню аватара → «Профиль».'}
        error={error}
      >
        {(id, describedBy) => (
          <div className={styles.row}>
            <TextInput
              id={id}
              aria-describedby={describedBy}
              value={value}
              onChange={(event) => {
                setValue(event.target.value);
                setFound(null);
                setError(null);
              }}
              onKeyDown={(event) => {
                if (event.key === 'Enter') {
                  event.preventDefault();
                  void lookup();
                }
              }}
              placeholder="0192f4a1-7c3e-7b10-9a5d-…"
              disabled={disabled}
              invalid={Boolean(error)}
              spellCheck={false}
              autoComplete="off"
            />
            <AppButton
              onClick={() => void lookup()}
              disabled={disabled || !value.trim()}
              loading={pending && !found}
            >
              Найти
            </AppButton>
          </div>
        )}
      </Field>

      {found && (
        <div className={styles.result}>
          <Avatar name={found.displayName} avatarUrl={found.avatarUrl} size={44} />
          <span className={styles.names}>
            <span className={styles.name}>{found.displayName}</span>
            <span className={styles.username}>@{found.username}</span>
          </span>
          <AppButton variant="primary" size="sm" onClick={() => void confirm()} loading={pending}>
            {actionLabel}
          </AppButton>
        </div>
      )}
    </div>
  );
}
