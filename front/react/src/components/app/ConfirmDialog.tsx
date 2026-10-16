import { useState, type ReactNode } from 'react';
import { errorMessage } from '../../api/client';
import { Modal } from '../ui/Modal';
import { AppButton } from './AppButton';
import { Field, TextInput } from './Field';
import styles from './ConfirmDialog.module.css';

interface ConfirmDialogProps {
  title: string;
  description: ReactNode;
  confirmLabel: string;
  tone?: 'primary' | 'danger';
  /** Требует ввести точную фразу (например, название группы) перед подтверждением. */
  confirmationText?: string;
  onConfirm: () => Promise<void>;
  onClose: () => void;
}

const TITLE_ID = 'confirm-dialog-title';

/** Подтверждение необратимого или значимого действия. Ошибку сервера показывает внутри окна. */
export function ConfirmDialog({
  title,
  description,
  confirmLabel,
  tone = 'primary',
  confirmationText,
  onConfirm,
  onClose,
}: ConfirmDialogProps) {
  const [typed, setTyped] = useState('');
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const canConfirm = confirmationText === undefined || typed === confirmationText;

  const handleConfirm = async () => {
    setPending(true);
    setError(null);
    try {
      await onConfirm();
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
        <div className={styles.description}>{description}</div>
        {confirmationText !== undefined && (
          <Field label={<>Введите «{confirmationText}» для подтверждения</>}>
            {(id) => (
              <TextInput
                id={id}
                value={typed}
                onChange={(event) => setTyped(event.target.value)}
                autoComplete="off"
              />
            )}
          </Field>
        )}
        {error && (
          <p className={styles.error} role="alert">
            {error}
          </p>
        )}
      </div>
      <footer className={styles.footer}>
        <AppButton variant="ghost" onClick={onClose} disabled={pending}>
          Отмена
        </AppButton>
        <AppButton
          variant={tone === 'danger' ? 'danger' : 'primary'}
          onClick={() => void handleConfirm()}
          disabled={!canConfirm}
          loading={pending}
        >
          {confirmLabel}
        </AppButton>
      </footer>
    </Modal>
  );
}
