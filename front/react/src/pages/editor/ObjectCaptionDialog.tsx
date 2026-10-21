import { useState } from 'react';
import { Modal } from '../../components/ui/Modal';
import { AppButton } from '../../components/app/AppButton';
import { Field, TextInput } from '../../components/app/Field';

export function ObjectCaptionDialog({ kind, onInsert, onClose }: {
  kind: 'Table' | 'Image'; onInsert: (caption: string | null) => void; onClose: () => void;
}) {
  const [caption, setCaption] = useState('');
  return <Modal labelledBy="object-caption-title" onClose={onClose}>
    <h2 id="object-caption-title">{kind === 'Table' ? 'Подпись таблицы' : 'Подпись рисунка'}</h2>
    <form onSubmit={(event) => { event.preventDefault(); onInsert(caption.trim() || null); }}>
      <Field label="Название" hint="Номер добавляется автоматически. Название можно изменить в документе.">{(id) =>
        <TextInput id={id} value={caption} maxLength={1000} onChange={(event) => setCaption(event.target.value)} />}</Field>
      <AppButton type="submit" variant="primary">Вставить</AppButton>{' '}
      <AppButton onClick={() => onInsert(null)}>Без подписи</AppButton>{' '}
      <AppButton onClick={onClose}>Отмена</AppButton>
    </form>
  </Modal>;
}
