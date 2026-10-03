import { useMemo, useState } from 'react';
import { Link } from 'react-router';
import { Badge } from '../../components/app/Badge';
import { DemoNotice } from '../../components/app/DemoNotice';
import { TextInput } from '../../components/app/Field';
import { PageHeader } from '../../components/app/PageHeader';
import { EmptyState } from '../../components/app/StateViews';
import { CommentIcon, FilePlusIcon, PenIcon, SearchIcon } from '../../components/icons';
import { useCurrentUser } from '../../auth/currentUserContext';
import { useDemoData } from '../../demo/useDemoData';
import type { DemoDocument } from '../../demo/types';
import { formatDate } from '../../utils/format';
import styles from './HomePage.module.css';

const PREVIEW_LINE_WIDTHS = ['92%', '84%', '96%', '70%', '88%', '60%'];

function DocumentCard({ document }: { document: DemoDocument }) {
  const openComments = document.comments.filter((comment) => !comment.resolved).length;
  const headings = document.blocks.filter((block) => block.type === 'heading-1' && block.text).slice(0, 2);

  return (
    <Link to={`/app/documents/${document.id}`} className={styles.card}>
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
        {document.groupName && <Badge tone="blue">{document.groupName}</Badge>}
      </div>
    </Link>
  );
}

export function HomePage() {
  const { user } = useCurrentUser();
  const { documents } = useDemoData();
  const [query, setQuery] = useState('');

  const filtered = useMemo(() => {
    const needle = query.trim().toLocaleLowerCase('ru');
    return needle ? documents.filter((doc) => doc.title.toLocaleLowerCase('ru').includes(needle)) : documents;
  }, [documents, query]);

  return (
    <>
      <PageHeader
        eyebrow="Главная"
        title={`Здравствуйте, ${user.displayName}`}
        description="Ваши работы: личные и созданные в группах."
      />
      <DemoNotice>
        API документов в бэкенде пока нет: файлы ниже — демонстрационные и хранятся только в этом браузере.
      </DemoNotice>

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

      {filtered.length === 0 && query ? (
        <EmptyState
          title="Ничего не найдено"
          description={`Нет файлов, в названии которых есть «${query}».`}
        />
      ) : (
        <div className={styles.grid}>
          <Link to="/app/documents/new" className={styles.createCard}>
            <span className={`${styles.createIcon} grad-bg`}>
              <FilePlusIcon size={30} stroke="#FFFFFF" />
            </span>
            <span className={styles.createTitle}>Создать файл</span>
            <span className={styles.createHint}>Выберите стиль — оформление настроится само</span>
          </Link>
          {filtered.map((document) => (
            <DocumentCard key={document.id} document={document} />
          ))}
        </div>
      )}
    </>
  );
}
