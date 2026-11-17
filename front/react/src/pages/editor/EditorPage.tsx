import { useState } from 'react';
import { useNavigate, useParams } from 'react-router';
import { apiRequest, errorMessage } from '../../api/client';
import type { DocumentSummary } from '../../api/documents';
import { AppButton } from '../../components/app/AppButton';
import { EmptyState } from '../../components/app/StateViews';
import { useDemoData } from '../../demo/useDemoData';

/** Старый localStorage остаётся резервной копией. Редактировать можно серверную копию. */
export function EditorPage() {
  const { draftId } = useParams();
  const data = useDemoData();
  const draft = data.documents.find(document => document.id === draftId);
  const navigate = useNavigate();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const migrate = async () => {
    if (!draft) return;
    setBusy(true);
    try {
      const created = await apiRequest<DocumentSummary>('/api/v1/documents/migrate-draft', {
        method: 'POST', body: { title: draft.title, blocks: draft.blocks },
      });
      navigate(`/app/documents/${created.id}`);
    } catch (reason) { setError(errorMessage(reason)); setBusy(false); }
  };
  return <>
    <EmptyState title={draft?.title ?? 'Черновик не найден'}
      description="Для редактирования перенесите текст на сервер. Исходный локальный черновик, его стиль и комментарии останутся в браузере как резервная копия."
      action={draft ? <AppButton loading={busy} disabled={busy} onClick={() => void migrate()}>Создать серверную копию</AppButton> : <AppButton to="/app">К моим файлам</AppButton>} />
    {error && <p role="alert">{error}</p>}
  </>;
}
