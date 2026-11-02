import { useState } from 'react';
import { Link } from 'react-router';
import { errorMessage } from '../../api/client';
import { DOCUMENT_TITLE_MAX_LENGTH, documentsApi } from '../../api/documents';
import { useApiQuery } from '../../api/useApiQuery';
import { useAuth } from '../../auth/authContext';
import { useCurrentUser } from '../../auth/currentUserContext';
import { Badge } from '../../components/app/Badge';
import { ConfirmDialog } from '../../components/app/ConfirmDialog';
import { DemoNotice } from '../../components/app/DemoNotice';
import { TextInput } from '../../components/app/Field';
import { PageHeader } from '../../components/app/PageHeader';
import { PromptDialog } from '../../components/app/PromptDialog';
import { EmptyState, ErrorState, LoadingState } from '../../components/app/StateViews';
import { useToast } from '../../components/app/toastContext';
import { CommentIcon, ExportIcon, FilePlusIcon, PenIcon, SearchIcon, TrashIcon, UploadIcon } from '../../components/icons';
import { useDemoData } from '../../demo/useDemoData';
import type { DemoDocument } from '../../demo/types';
import { contentHiddenForGlobalAdmin } from '../../documents/access';
import {
  canManageEntry,
  deleteDocument,
  loadDocumentEntries,
  renameDocument,
  type DocumentEntry,
} from '../../documents/operations';
import { formatDate } from '../../utils/format';
import styles from './HomePage.module.css';

const PREVIEW_LINE_WIDTHS = ['92%', '84%', '96%', '70%', '88%', '60%'];

function Preview({ headings = [] }: { headings?: { id: string; text: string }[] }) {
  return (
    <div className={styles.preview} aria-hidden="true">
      <div className={styles.page}>
        {headings.map((heading) => (
          <span key={heading.id} className={styles.previewHeading}>
            {heading.text}
          </span>
        ))}
        {PREVIEW_LINE_WIDTHS.map((width, index) => (
          <span key={index} className={styles.previewLine} style={{ width }} />
        ))}
      </div>
    </div>
  );
}

interface ServerCardProps {
  entry: DocumentEntry;
  hidden: boolean;
  onRename: () => void;
  onDelete: () => void;
}

function ServerDocumentCard({ entry, hidden, onRename, onDelete }: ServerCardProps) {
  const toast = useToast();
  const [downloading, setDownloading] = useState(false);
  const { item } = entry;
  const manage = canManageEntry(entry);

  const download = async () => {
    setDownloading(true);
    try {
      await documentsApi.download(item.id, item.title);
    } catch (reason) {
      toast.show(errorMessage(reason), 'error');
    } finally {
      setDownloading(false);
    }
  };

  const body = (
    <div className={styles.cardBody}>
      <span className={styles.cardTitle}>{item.title}</span>
      <span className={styles.cardMeta}>
        <span className={styles.metaItem}>
          <PenIcon size={14} stroke="currentColor" />
          {formatDate(item.updatedAtUtc)}
        </span>
      </span>
      <span className={styles.badges}>
        {entry.groupName && <Badge tone="blue">{entry.groupName}</Badge>}
        {!entry.own && <Badge>Чужая работа</Badge>}
        {hidden && <Badge tone="warning">Содержимое скрыто</Badge>}
      </span>
    </div>
  );

  return (
    <div className={styles.card}>
      {hidden ? (
        // #116: глобальный admin не открывает содержимое чужих документов через интерфейс.
        <div className={styles.cardLink} title="Глобальный администратор не просматривает чужие документы">
          <Preview />
          {body}
        </div>
      ) : (
        <Link to={`/app/documents/${item.id}`} className={styles.cardLink}>
          <Preview />
          {body}
        </Link>
      )}
      <div className={styles.cardActions}>
        {!hidden && (
          <button
            type="button"
            className={styles.cardAction}
            onClick={() => void download()}
            disabled={downloading}
            title="Скачать сохранённый DOCX"
          >
            <ExportIcon size={15} stroke="currentColor" /> DOCX
          </button>
        )}
        {!hidden && manage && (
          <button type="button" className={styles.cardAction} onClick={onRename}>
            <PenIcon size={15} stroke="currentColor" /> Переименовать
          </button>
        )}
        {manage && (
          <button type="button" className={styles.cardActionDanger} onClick={onDelete} aria-label="Удалить">
            <TrashIcon size={15} stroke="currentColor" />
          </button>
        )}
      </div>
    </div>
  );
}

function DemoDocumentCard({ document }: { document: DemoDocument }) {
  const openComments = document.comments.filter((comment) => !comment.resolved).length;
  const headings = document.blocks.filter((block) => block.type === 'heading-1' && block.text).slice(0, 2);

  return (
    <Link to={`/app/drafts/${document.id}`} className={`${styles.card} ${styles.cardLink}`}>
      <Preview headings={headings} />
      <div className={styles.cardBody}>
        <span className={styles.cardTitle}>{document.title}</span>
        <span className={styles.cardMeta}>
          <span className={styles.metaItem}>
            <PenIcon size={14} stroke="currentColor" />
            {formatDate(document.updatedAt)}
          </span>
          {openComments > 0 && (
            <span className={styles.comments} title={`Открытых комментариев: ${openComments}`}>
              <CommentIcon size={15} stroke="currentColor" />
              {openComments}
            </span>
          )}
        </span>
        <span className={styles.badges}>
          <Badge tone="warning">Демо</Badge>
          {document.groupName && <Badge tone="blue">{document.groupName}</Badge>}
        </span>
      </div>
    </Link>
  );
}

type PendingAction = { kind: 'rename' | 'delete'; entry: DocumentEntry } | null;

export function HomePage() {
  const { user } = useCurrentUser();
  const { isGlobalAdmin } = useAuth();
  const toast = useToast();
  const { documents: drafts } = useDemoData();
  const [query, setQuery] = useState('');
  const [pending, setPending] = useState<PendingAction>(null);

  const server = useApiQuery((signal) => loadDocumentEntries(user.id, signal), [user.id], { sync: ['Group', 'Document'] });

  const needle = query.trim().toLocaleLowerCase('ru');
  const matches = (title: string) => !needle || title.toLocaleLowerCase('ru').includes(needle);
  const entries = (server.data?.entries ?? []).filter((entry) => matches(entry.item.title));
  const filteredDrafts = drafts.filter((draft) => matches(draft.title));

  // Удаление вызывается только из загруженного списка, поэтому данные уже есть.
  const removeEntry = (id: string) =>
    server.setData((previous) => ({
      memberships: previous?.memberships ?? [],
      entries: (previous?.entries ?? []).filter((entry) => entry.item.id !== id),
    }));

  return (
    <>
      <PageHeader
        eyebrow="Главная"
        title={`Здравствуйте, ${user.displayName}`}
        description="Ваши работы: личные, созданные в группах и доступные вам в группах."
      />

      <div className={styles.toolbar}>
        <h2 className={styles.sectionTitle}>Мои файлы</h2>
        <label className={styles.search}>
          <SearchIcon size={18} stroke="var(--text-muted)" />
          <TextInput
            type="search"
            placeholder="Поиск по названию"
            value={query}
            onChange={(event) => setQuery(event.target.value)}
            aria-label="Поиск по названию"
          />
        </label>
      </div>

      {server.error ? (
        <ErrorState error={server.error} title="Не удалось загрузить документы" onRetry={server.reload} />
      ) : !server.data ? (
        <LoadingState label="Загружаем документы…" />
      ) : entries.length === 0 && needle ? (
        <EmptyState title="Ничего не найдено" description={`Нет файлов, в названии которых есть «${query}».`} />
      ) : (
        <div className={styles.grid}>
          <Link to="/app/documents/new" className={styles.createCard}>
            <span className={`${styles.createIcon} grad-bg`}>
              <FilePlusIcon size={30} stroke="#FFFFFF" />
            </span>
            <span className={styles.createTitle}>Создать файл</span>
            <span className={styles.createHint}>Выберите стиль — оформление настроится само</span>
          </Link>
          <Link to="/app/documents/import" className={styles.createCard}>
            <span className={`${styles.createIcon} grad-bg`}>
              <UploadIcon size={30} stroke="#FFFFFF" />
            </span>
            <span className={styles.createTitle}>Загрузить документ</span>
            <span className={styles.createHint}>Файл Word (.docx) — с его оформлением или с выбранным стилем</span>
          </Link>
          {entries.map((entry) => (
            <ServerDocumentCard
              key={entry.item.id}
              entry={entry}
              hidden={contentHiddenForGlobalAdmin(isGlobalAdmin, entry)}
              onRename={() => setPending({ kind: 'rename', entry })}
              onDelete={() => setPending({ kind: 'delete', entry })}
            />
          ))}
        </div>
      )}

      {filteredDrafts.length > 0 && (
        <section className={styles.drafts}>
          <h2 className={styles.sectionTitle}>Локальные черновики</h2>
          <DemoNotice>
            Эти файлы созданы до подключения API документов: они хранятся только в этом браузере и не
            попадают на сервер. Перенесите текст в новый документ, чтобы он сохранился.
          </DemoNotice>
          <div className={styles.grid}>
            {filteredDrafts.map((draft) => (
              <DemoDocumentCard key={draft.id} document={draft} />
            ))}
          </div>
        </section>
      )}

      {pending?.kind === 'rename' && (
        <PromptDialog
          title="Переименовать документ"
          label="Название"
          initialValue={pending.entry.item.title}
          confirmLabel="Сохранить"
          maxLength={DOCUMENT_TITLE_MAX_LENGTH}
          onClose={() => setPending(null)}
          onConfirm={async (title) => {
            await renameDocument(pending.entry.item.id, title);
            setPending(null);
            toast.show('Название сохранено.');
            server.reload();
          }}
        />
      )}

      {pending?.kind === 'delete' && (
        <ConfirmDialog
          title="Удалить документ?"
          description={
            pending.entry.item.groupId
              ? 'Документ будет удалён из группы для всех участников. Отменить удаление нельзя.'
              : 'Документ и его файл будут удалены с сервера. Отменить удаление нельзя.'
          }
          confirmLabel="Удалить навсегда"
          tone="danger"
          confirmationText={pending.entry.item.title}
          onClose={() => setPending(null)}
          onConfirm={async () => {
            await deleteDocument(pending.entry.item);
            removeEntry(pending.entry.item.id);
            setPending(null);
            toast.show('Документ удалён.');
          }}
        />
      )}
    </>
  );
}
