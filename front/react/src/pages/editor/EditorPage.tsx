import { useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { Link, useNavigate, useParams } from 'react-router';
import { useCurrentUser } from '../../auth/currentUserContext';
import { AppButton } from '../../components/app/AppButton';
import { Badge } from '../../components/app/Badge';
import { ConfirmDialog } from '../../components/app/ConfirmDialog';
import { EmptyState } from '../../components/app/StateViews';
import { useToast } from '../../components/app/toastContext';
import {
  BookmarkIcon,
  BranchIcon,
  BulletListIcon,
  CommitIcon,
  ImageIcon,
  NumberedListIcon,
  SendIcon,
  TrashIcon,
  WandIcon,
} from '../../components/icons';
import { demoDocuments, demoStyles } from '../../demo/demoStore';
import { BLOCK_LABELS, systemStyle } from '../../demo/styleDefaults';
import { useDemoData } from '../../demo/useDemoData';
import type { BlockType, DemoDocument, DocumentBlock, DocumentComment } from '../../demo/types';
import { formatTime } from '../../utils/format';
import { BlockEditor, type BlockEditorController } from './BlockEditor';
import { CommentsPanel } from './CommentsPanel';
import { computeNumbers } from './numbering';
import styles from './EditorPage.module.css';

const AUTOSAVE_DELAY_MS = 700;
const TITLE_MAX_LENGTH = 200;

/**
 * Локальный демо-черновик `/app/drafts/:draftId`: создан до подключения API документов и хранится
 * только в localStorage этого браузера. Серверные документы открывает `ServerEditorPage`.
 */
export function EditorPage() {
  const { draftId = '' } = useParams();
  const { documents } = useDemoData();
  const document = documents.find((item) => item.id === draftId);

  if (!document) {
    return (
      <EmptyState
        title="Черновик не найден"
        description="Локальные черновики хранятся только в том браузере, где были созданы."
        action={<AppButton to="/app">К моим файлам</AppButton>}
      />
    );
  }

  // key: при переходе к другому документу редактор начинает с чистого состояния.
  return <Editor key={document.id} document={document} />;
}

function Editor({ document }: { document: DemoDocument }) {
  const { user } = useCurrentUser();
  const navigate = useNavigate();
  const toast = useToast();
  const controllerRef = useRef<BlockEditorController | null>(null);

  const [blocks, setBlocks] = useState<DocumentBlock[]>(document.blocks);
  const [title, setTitle] = useState(document.title);
  const [activeBlockId, setActiveBlockId] = useState<string | null>(null);
  const [selectedCommentId, setSelectedCommentId] = useState<string | null>(null);
  const [savedAt, setSavedAt] = useState(() => new Date(document.updatedAt));
  const [confirmDelete, setConfirmDelete] = useState(false);

  const style = demoStyles.get(document.styleId) ?? systemStyle;
  const numbers = useMemo(() => computeNumbers(blocks, style), [blocks, style]);
  const activeBlock = blocks.find((block) => block.id === activeBlockId);
  const commentedIds = useMemo(
    () => new Set(document.comments.filter((comment) => !comment.resolved).map((comment) => comment.blockId)),
    [document.comments],
  );
  const selectedComment = document.comments.find((comment) => comment.id === selectedCommentId);

  // Автосохранение рабочего черновика: это не коммит и в историю версий не попадает.
  // После сохранения хранилище возвращает тот же массив, поэтому «есть несохранённое» — это просто сравнение ссылок.
  const savePending = blocks !== document.blocks;
  const latestBlocks = useRef(blocks);
  const savedBlocks = useRef(document.blocks);

  useEffect(() => {
    latestBlocks.current = blocks;
    if (blocks === document.blocks) return;
    const timer = window.setTimeout(() => {
      demoDocuments.update(document.id, { blocks });
      savedBlocks.current = blocks;
      setSavedAt(new Date());
    }, AUTOSAVE_DELAY_MS);
    return () => window.clearTimeout(timer);
  }, [blocks, document.blocks, document.id]);

  // Не теряем последние правки, если пользователь уходит раньше срабатывания таймера.
  useEffect(
    () => () => {
      if (latestBlocks.current !== savedBlocks.current) {
        demoDocuments.update(document.id, { blocks: latestBlocks.current });
      }
    },
    [document.id],
  );

  const saveTitle = () => {
    const trimmed = title.trim();
    if (!trimmed) {
      setTitle(document.title);
      return;
    }
    if (trimmed !== document.title)
      demoDocuments.update(document.id, { title: trimmed.slice(0, TITLE_MAX_LENGTH) });
  };

  const setActiveType = (type: BlockType) => {
    if (!activeBlock) {
      toast.show('Поставьте курсор в абзац, который нужно оформить.', 'info');
      return;
    }
    setBlocks((list) => list.map((block) => (block.id === activeBlock.id ? { ...block, type } : block)));
  };

  const insertFigure = () => {
    const figure: DocumentBlock = { id: crypto.randomUUID(), type: 'figure-caption', text: '' };
    setBlocks((list) => {
      const index = activeBlock ? list.findIndex((block) => block.id === activeBlock.id) : list.length - 1;
      const updated = [...list];
      updated.splice(index + 1, 0, figure);
      return updated;
    });
    requestAnimationFrame(() => controllerRef.current?.focusBlock(figure.id, 0));
  };

  const selectComment = (comment: DocumentComment) => {
    setSelectedCommentId(comment.id);
    controllerRef.current?.focusBlock(comment.blockId);
  };

  const headings = blocks.filter(
    (block) => block.type === 'heading-1' || block.type === 'heading-2' || block.type === 'heading-3',
  );

  const toolButton = (type: BlockType, label: string, icon?: ReactNode) => (
    <button
      key={type}
      type="button"
      className={activeBlock?.type === type ? styles.toolActive : styles.tool}
      // mousedown не забирает фокус у абзаца — каретка остаётся на месте.
      onMouseDown={(event) => event.preventDefault()}
      onClick={() => setActiveType(type)}
      aria-pressed={activeBlock?.type === type}
    >
      {icon}
      {label}
    </button>
  );

  return (
    <div className={styles.page}>
      <div className={styles.fileBar}>
        <div className={styles.fileInfo}>
          <input
            className={styles.title}
            value={title}
            maxLength={TITLE_MAX_LENGTH}
            onChange={(event) => setTitle(event.target.value)}
            onBlur={saveTitle}
            onKeyDown={(event) => {
              if (event.key === 'Enter') event.currentTarget.blur();
            }}
            aria-label="Название документа"
          />
          <span className={styles.meta}>
            <span className={styles.branch} title="Ветки появятся вместе с API версий документа">
              <BranchIcon size={15} />
              {document.branch}
            </span>
            <span>
              стиль: <Link to={`/app/styles/${style.id}`}>{style.name}</Link>
            </span>
            {document.groupName && <Badge tone="blue">{document.groupName}</Badge>}
            <span className={styles.saved} aria-live="polite">
              {savePending ? 'Сохраняем черновик…' : `Черновик сохранён ${formatTime(savedAt)}`}
            </span>
            <Badge tone="warning">Локальный черновик</Badge>
          </span>
        </div>
        <div className={styles.fileActions}>
          <AppButton
            size="sm"
            disabled
            icon={<BranchIcon size={15} stroke="currentColor" />}
            title="Ветки появятся вместе с API версий документа"
          >
            Новая ветка
          </AppButton>
          <AppButton
            size="sm"
            variant="primary"
            disabled
            icon={<CommitIcon size={15} stroke="currentColor" />}
            title="Коммиты появятся вместе с API версий документа"
          >
            Коммит
          </AppButton>
        </div>
      </div>

      <div className={styles.toolbar} role="toolbar" aria-label="Оформление абзаца">
        <div className={styles.toolGroup}>
          {toolButton('heading-1', BLOCK_LABELS['heading-1'])}
          {toolButton('heading-2', BLOCK_LABELS['heading-2'])}
          {toolButton('heading-3', BLOCK_LABELS['heading-3'])}
          {toolButton('body', BLOCK_LABELS.body)}
        </div>
        <div className={styles.toolGroup}>
          {toolButton(
            'numbered-list',
            BLOCK_LABELS['numbered-list'],
            <NumberedListIcon size={17} stroke="currentColor" />,
          )}
          {toolButton(
            'unordered-list',
            BLOCK_LABELS['unordered-list'],
            <BulletListIcon size={17} stroke="currentColor" />,
          )}
        </div>
        <div className={styles.toolGroup}>
          {toolButton(
            'bibliography-item',
            BLOCK_LABELS['bibliography-item'],
            <BookmarkIcon size={16} stroke="currentColor" />,
          )}
          <button
            type="button"
            className={styles.tool}
            onMouseDown={(event) => event.preventDefault()}
            onClick={insertFigure}
          >
            <ImageIcon size={17} stroke="currentColor" />
            Изображение
          </button>
        </div>
      </div>

      <div className={styles.workspace}>
        <aside className={styles.outline} aria-label="Содержание">
          <span className={styles.sideTitle}>Содержание</span>
          {headings.length === 0 ? (
            <p className={styles.outlineEmpty}>Добавьте заголовки — они появятся здесь.</p>
          ) : (
            <ul className={styles.outlineList}>
              {headings.map((heading) => (
                <li key={heading.id}>
                  <button
                    type="button"
                    className={heading.id === activeBlockId ? styles.outlineItemActive : styles.outlineItem}
                    data-level={heading.type.slice(-1)}
                    onClick={() => controllerRef.current?.focusBlock(heading.id)}
                  >
                    {numbers.get(heading.id) && (
                      <span className={styles.outlineNumber}>{numbers.get(heading.id)}</span>
                    )}
                    <span className={styles.outlineText}>{heading.text || 'Без названия'}</span>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </aside>

        <div className={styles.paper}>
          <BlockEditor
            blocks={blocks}
            onChange={setBlocks}
            style={style}
            numbers={numbers}
            activeBlockId={activeBlockId}
            onActiveChange={setActiveBlockId}
            commentedIds={commentedIds}
            highlightedId={selectedComment?.blockId ?? null}
            controllerRef={controllerRef}
          />
        </div>

        <aside className={styles.side}>
          <CommentsPanel
            comments={document.comments}
            blocks={blocks}
            selectedId={selectedCommentId}
            onSelect={selectComment}
            onReply={(commentId, text) => demoDocuments.reply(document.id, commentId, user.displayName, text)}
          />

          <div className={styles.actions}>
            <span className={styles.sideTitle}>Действия</span>
            <AppButton
              size="sm"
              disabled
              icon={<SendIcon size={15} stroke="currentColor" />}
              title="Появится вместе с API проверок"
            >
              Запросить проверку
            </AppButton>
            <AppButton
              size="sm"
              disabled
              icon={<WandIcon size={15} stroke="currentColor" />}
              title="Автоформатирование выполняет сервер — появится вместе с API документов"
            >
              Автоформатирование
            </AppButton>
            <p className={styles.actionsHint}>
              Это локальный черновик: он не сохраняется на сервере. Создайте документ и перенесите текст, чтобы
              работать с ним через сервер.
            </p>
            <AppButton
              size="sm"
              variant="danger"
              icon={<TrashIcon size={15} stroke="currentColor" />}
              onClick={() => setConfirmDelete(true)}
            >
              Удалить документ
            </AppButton>
          </div>
        </aside>
      </div>

      {confirmDelete && (
        <ConfirmDialog
          title="Удалить документ?"
          description="Локальный черновик будет удалён из этого браузера."
          confirmLabel="Удалить"
          tone="danger"
          confirmationText={document.title}
          onClose={() => setConfirmDelete(false)}
          onConfirm={async () => {
            demoDocuments.remove(document.id);
            toast.show('Документ удалён.');
            navigate('/app', { replace: true });
          }}
        />
      )}
    </div>
  );
}
