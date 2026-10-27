import { useState } from 'react';
import { Modal } from '../../components/ui/Modal';
import { AppButton } from '../../components/app/AppButton';
import { Field, TextInput } from '../../components/app/Field';
import styles from '../../components/app/ConfirmDialog.module.css';

const TITLE_ID = 'object-caption-title';

export function ObjectCaptionDialog({ kind, onInsert, onClose }: {
  kind: 'Table' | 'Image'; onInsert: (caption: string | null) => void; onClose: () => void;
}) {
  const [caption, setCaption] = useState('');
  return <Modal labelledBy={TITLE_ID} onClose={onClose} className={styles.dialog}>
    <form onSubmit={(event) => { event.preventDefault(); onInsert(caption.trim() || null); }}>
      <div className={styles.body}>
        <h2 id={TITLE_ID} className={styles.title}>{kind === 'Table' ? 'Подпись таблицы' : 'Подпись рисунка'}</h2>
        <Field label="Название" hint="Номер добавляется автоматически. Название можно изменить в документе.">{(id, describedBy) =>
          <TextInput id={id} aria-describedby={describedBy} value={caption} maxLength={1000} autoFocus
            onChange={(event) => setCaption(event.target.value)} />}</Field>
      </div>
      <footer className={styles.footer}>
        <AppButton variant="ghost" onClick={onClose}>Отмена</AppButton>
        <AppButton onClick={() => onInsert(null)}>Без подписи</AppButton>
        <AppButton type="submit" variant="primary">Вставить</AppButton>
      </footer>
    </form>
  </Modal>;
}
