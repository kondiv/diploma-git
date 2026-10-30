import { Link } from 'react-router';
import { documentsApi } from '../../api/documents';
import type { GroupDetails, GroupRole } from '../../api/types';
import { useApiQuery } from '../../api/useApiQuery';
import { useAuth } from '../../auth/authContext';
import { useCurrentUser } from '../../auth/currentUserContext';
import { AppButton } from '../../components/app/AppButton';
import { Badge } from '../../components/app/Badge';
import { Panel } from '../../components/app/Panel';
import { ErrorState, LoadingState } from '../../components/app/StateViews';
import { DocumentIcon, FilePlusIcon } from '../../components/icons';
import { formatDate } from '../../utils/format';
import styles from './GroupDocumentsPanel.module.css';

interface GroupDocumentsPanelProps {
  group: GroupDetails;
  /** Роль текущего пользователя; `admin` — текущий администратор группы. */
  role: GroupRole | 'admin';
}

/**
 * Работы группы. Список фильтрует сервер: администратор, Manager и Reviewer видят все работы,
 * Member — свои и, если включено «Участники видят работы друг друга», работы остальных.
 */
export function GroupDocumentsPanel({ group, role }: GroupDocumentsPanelProps) {
  const { user } = useCurrentUser();
  const { isGlobalAdmin } = useAuth();
  const query = useApiQuery(
    async (signal) => {
      const documents = await documentsApi.listForGroup(group.id, signal);
      // #116: глобальному admin нужен признак «своего» документа, а в списке группы его нет.
      const own = isGlobalAdmin ? new Set((await documentsApi.listCreated(signal)).map((item) => item.id)) : null;
      return { documents, own };
    },
    [group.id, user.id, isGlobalAdmin, role, group.membersCanViewDocuments],
    { sync: ['Group', 'Document'] },
  );

  const onlyOwn = role === 'Member' && !group.membersCanViewDocuments;

  return (
    <Panel
      title="Работы группы"
      description={
        onlyOwn
          ? 'Вы видите только свои работы: администратор или руководитель группы не открыл участникам доступ к работам друг друга.'
          : 'Работы, созданные в группе. Они принадлежат группе и остаются в ней при выходе автора.'
      }
      actions={
        group.status === 'Active' ? (
          <AppButton
            to={`/app/documents/new?group=${group.id}`}
            size="sm"
            variant="primary"
            icon={<FilePlusIcon size={15} stroke="#FFFFFF" />}
          >
            Новая работа
          </AppButton>
        ) : undefined
      }
    >
      {query.error ? (
        <ErrorState error={query.error} title="Не удалось загрузить работы" onRetry={query.reload} />
      ) : !query.data ? (
        <LoadingState label="Загружаем работы…" />
      ) : query.data.documents.length === 0 ? (
        <p className={styles.empty}>
          {onlyOwn ? 'У вас пока нет работ в этой группе.' : 'В группе пока нет работ.'}
        </p>
      ) : (
        <ul className={styles.list}>
          {query.data.documents.map((document) => {
            const hidden = query.data?.own ? !query.data.own.has(document.id) : false;
            const body = (
              <>
                <DocumentIcon size={18} stroke="currentColor" />
                <span className={styles.title}>{document.title}</span>
                {hidden && <Badge tone="warning">Содержимое скрыто</Badge>}
                <span className={styles.date}>{formatDate(document.updatedAtUtc)}</span>
              </>
            );
            return (
              <li key={document.id}>
                {hidden ? (
                  <div className={styles.item} title="Глобальный администратор не просматривает чужие документы">
                    {body}
                  </div>
                ) : (
                  <Link to={`/app/documents/${document.id}`} className={styles.item}>
                    {body}
                  </Link>
                )}
              </li>
            );
          })}
        </ul>
      )}
    </Panel>
  );
}
