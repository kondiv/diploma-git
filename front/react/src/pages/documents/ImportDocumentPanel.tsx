// Проверяет выбранный DOCX и загружает его в личное пространство пользователя.
import { useState, type ChangeEvent } from 'react';
import { useNavigate } from 'react-router';
import { documentsApi } from '../../api/documents';
import { errorMessage } from '../../api/client';
import { Panel } from '../../components/app/Panel';

const MAX_DOCX_SIZE_BYTES = 20 * 1024 * 1024;
const DOCX_ACCEPT = '.docx,application/vnd.openxmlformats-officedocument.wordprocessingml.document';

export function ImportDocumentPanel() {
  const navigate = useNavigate();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const upload = async (file: File) => {
    setError(null);
    const hasDocxExtension = file.name.toLowerCase().endsWith('.docx');
    const hasValidSize = file.size > 0 && file.size <= MAX_DOCX_SIZE_BYTES;

    if (!hasDocxExtension || !hasValidSize) {
      setError('Выберите DOCX размером до 20 МБ.');
      return;
    }
    setBusy(true);
    try {
      const document = await documentsApi.importPersonal(file);
      navigate(`/app/documents/${document.id}`);
    } catch (reason) {
      setError(errorMessage(reason));
      setBusy(false);
    }
  };

  const handleFileChange = (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.currentTarget.files?.[0];
    event.currentTarget.value = '';

    if (file) {
      void upload(file);
    }
  };

  return (
    <Panel
      title="Загрузить DOCX"
      description="Импорт в личное пространство с сохранением исходного оформления. Для групп загрузка недоступна."
    >
      <label>
        Документ Word (.docx), до 20 МБ
        <input type="file" accept={DOCX_ACCEPT} disabled={busy} onChange={handleFileChange} />
      </label>
      {busy && <p role="status">Загружаем документ…</p>}
      {error && <p role="alert">{error}</p>}
    </Panel>
  );
}
