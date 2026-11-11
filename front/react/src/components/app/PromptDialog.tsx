import { useState } from 'react';
import { errorMessage } from '../../api/client';
import { Modal } from '../ui/Modal';
import { AppButton } from './AppButton';
import { Field, TextInput } from './Field';
import styles from './ConfirmDialog.module.css';

interface PromptDialogProps {
  title: string;
  label: string;
  initialValue: string;
  confirmLabel: string;
  maxLength: number;
  /** Сохраняет значение; ошибка сервера показывается внутри окна. */
  onConfirm: (value: string) => Promise<void>;
  onClose: () => void;
}

const TITLE_ID = 'prompt-dialog-title';

/** Окно ввода одного значения (например, нового названия). */
export function PromptDialog({
  title,
  label,
  initialValue,
  confirmLabel,
  maxLength,
  onConfirm,
  onClose,
}: PromptDialogProps) {
  const [value, setValue] = useState(initialValue);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const trimmed = value.trim();
  const validation = !trimmed
    ? 'Значение не может быть пустым.'
    : trimmed.length > maxLength
      ? `Не длиннее ${maxLength} символов.`
      : null;

  const handleConfirm = async () => {
    if (validation || trimmed === initialValue) return;
    setPending(true);
    setError(null);
    try {
      await onConfirm(trimmed);
    } catch (reason) {
      setError(errorMessage(reason));
      setPending(false);
    }
  };

  return (
    <Modal labelledBy={TITLE_ID} onClose={pending ? undefined : onClose} className={styles.dialog}>
      <div className={styles.body}>
        <h2 id={TITLE_ID} className={styles.title}>
          {title}
        </h2>
        <Field
          label={label}
          error={error ?? (value !== initialValue ? validation : null)}
          counter={{ value: trimmed.length, max: maxLength }}
        >
          {(id, describedBy) => (
            <TextInput
              id={id}
              aria-describedby={describedBy}
              value={value}
              maxLength={maxLength}
              onChange={(event) => setValue(event.target.value)}
              onKeyDown={(event) => {
                if (event.key === 'Enter') void handleConfirm();
              }}
              autoFocus
              autoComplete="off"
            />
          )}
        </Field>
      </div>
      <footer className={styles.footer}>
        <AppButton variant="ghost" onClick={onClose} disabled={pending}>
          Отмена
        </AppButton>
        <AppButton
          variant="primary"
          onClick={() => void handleConfirm()}
          disabled={Boolean(validation) || trimmed === initialValue}
          loading={pending}
        >
          {confirmLabel}
        </AppButton>
      </footer>
    </Modal>
  );
}
