import { useParams } from 'react-router';
import { ApiError } from '../../api/client';
import { documentsApi } from '../../api/documents';
import { useApiQuery } from '../../api/useApiQuery';
import { useAuth } from '../../auth/authContext';
import { useCurrentUser } from '../../auth/currentUserContext';
import { AppButton } from '../../components/app/AppButton';
import { EmptyState, ErrorState, LoadingState } from '../../components/app/StateViews';
import { contentHiddenForGlobalAdmin, resolveDocumentAccess, type DocumentAccess } from '../../documents/access';
import { ServerDocumentEditor } from './ServerDocumentEditor';

/** Серверный документ `/app/documents/:id`: сначала права и принадлежность, затем содержимое. */
export function ServerEditorPage() {
  const { documentId = '' } = useParams();
  const { user } = useCurrentUser();
  const { isGlobalAdmin } = useAuth();

  const access = useApiQuery(
    (signal) => resolveDocumentAccess(documentId, user.id, signal),
    [documentId, user.id],
  );

  if (access.error) return <ErrorState error={access.error} title="Документ недоступен" onRetry={access.reload} />;
  if (!access.data) return <LoadingState label="Проверяем доступ…" />;

  // #116: для глобального admin содержимое чужого документа не запрашивается вовсе.
  if (contentHiddenForGlobalAdmin(isGlobalAdmin, access.data)) {
    return (
      <EmptyState
        title="Содержимое недоступно"
        description="Глобальный администратор не просматривает содержимое чужих документов через интерфейс. Административные действия доступны в разделах групп."
        action={<AppButton to="/app">К моим файлам</AppButton>}
      />
    );
  }

  // key: смена документа или пользователя начинает загрузку и редактирование с чистого состояния.
  return <DocumentLoader key={`${user.id}:${documentId}`} documentId={documentId} access={access.data} />;
}

function DocumentLoader({ documentId, access }: { documentId: string; access: DocumentAccess }) {
  const document = useApiQuery((signal) => documentsApi.get(documentId, signal), [documentId]);

  if (document.error) {
    const notFound = document.error instanceof ApiError && document.error.status === 404;
    return notFound ? (
      <EmptyState
        title="Документ не найден"
        description="Документ удалён или у вас больше нет к нему доступа."
        action={<AppButton to="/app">К моим файлам</AppButton>}
      />
    ) : (
      <ErrorState error={document.error} title="Не удалось открыть документ" onRetry={document.reload} />
    );
  }
  if (!document.data) return <LoadingState label="Открываем документ…" />;
  return <ServerDocumentEditor details={document.data} access={access} />;
}

