import { SYSTEM_STYLE_ID, gostElements, systemStyle } from './styleDefaults';
import type {
  BlockType,
  DemoDocument,
  DemoNotification,
  DemoStyle,
  DocumentBlock,
  DocumentComment,
} from './types';

/**
 * Локальное хранилище демо-данных для разделов без API (документы, стили, уведомления).
 * Данные лежат в localStorage отдельно для каждого пользователя и на сервер не отправляются.
 * Когда появятся ручки бэкенда, этот модуль заменяется клиентом API с теми же операциями.
 */

interface DemoState {
  documents: DemoDocument[];
  styles: DemoStyle[];
  notifications: DemoNotification[];
}

const STORAGE_PREFIX = 'branched:demo:';
const REVIEWER_NAME = 'Руководитель группы';

let ownerId: string | null = null;
let state: DemoState = { documents: [], styles: [], notifications: [] };
const listeners = new Set<() => void>();

const now = () => new Date().toISOString();
const newId = () => crypto.randomUUID();

function block(type: BlockType, text: string): DocumentBlock {
  return { id: newId(), type, text };
}

/** Начальная структура работы по шаблону: введение, основная часть, заключение, источники. */
function templateBlocks(): DocumentBlock[] {
  return [
    block('heading-1', 'Введение'),
    block('body', ''),
    block('heading-1', 'Основная часть'),
    block('heading-2', 'Постановка задачи'),
    block('body', ''),
    block('heading-1', 'Заключение'),
    block('body', ''),
    block('heading-1', 'Список использованных источников'),
    block('bibliography-item', ''),
  ];
}

function seed(): DemoState {
  const createdAt = new Date(Date.now() - 3 * 24 * 3600 * 1000).toISOString();
  const blocks = [
    block('heading-1', 'Введение'),
    block(
      'body',
      'Развитие беспилотных авиационных систем за последние десять лет привело к появлению новых классов задач в области навигации и связи.',
    ),
    block('heading-1', 'Анализ предметной области'),
    block('heading-2', 'Постановка задачи'),
    block('numbered-list', 'анализ существующих решений;'),
    block('numbered-list', 'разработка алгоритма маршрутизации;'),
    block('numbered-list', 'оценка результатов на тестовом стенде.'),
    block('heading-2', 'Обзор литературы'),
    block('body', 'В работе рассмотрены отечественные и зарубежные подходы к планированию маршрута.'),
    block('heading-1', 'Список использованных источников'),
    block(
      'bibliography-item',
      'ГОСТ 7.32-2017. Отчёт о научно-исследовательской работе. Структура и правила оформления.',
    ),
  ];
  const documentId = newId();
  const comment: DocumentComment = {
    id: newId(),
    blockId: blocks[5].id,
    authorName: REVIEWER_NAME,
    text: 'Уточните формулировку задачи: какой критерий оптимальности маршрута?',
    createdAt: now(),
    resolved: false,
    replies: [],
  };

  return {
    styles: [],
    documents: [
      {
        id: documentId,
        title: 'Пример: Беспилотные системы',
        styleId: SYSTEM_STYLE_ID,
        groupId: null,
        groupName: null,
        branch: 'main',
        branches: ['main', 'черновик-глава-2'],
        blocks,
        comments: [comment],
        createdAt,
        updatedAt: createdAt,
      },
    ],
    notifications: [
      {
        id: newId(),
        title: REVIEWER_NAME,
        text: 'Добавил комментарий к работе «Пример: Беспилотные системы».',
        documentId,
        createdAt: now(),
        read: false,
      },
    ],
  };
}

function persist() {
  if (!ownerId) return;
  try {
    localStorage.setItem(STORAGE_PREFIX + ownerId, JSON.stringify(state));
  } catch {
    // Хранилище недоступно — данные живут до перезагрузки страницы.
  }
}

function update(recipe: (draft: DemoState) => DemoState) {
  state = recipe(state);
  persist();
  listeners.forEach((listener) => listener());
}

/** Загружает данные пользователя. Идемпотентно: повторный вызов с тем же id ничего не делает. */
export function ensureDemoOwner(id: string) {
  if (ownerId === id) return;
  ownerId = id;
  try {
    const raw = localStorage.getItem(STORAGE_PREFIX + id);
    state = raw ? (JSON.parse(raw) as DemoState) : seed();
  } catch {
    state = seed();
  }
  persist();
}

export function subscribeDemo(listener: () => void) {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

export function getDemoState() {
  return state;
}

// ---------- Документы ----------

export const demoDocuments = {
  create(input: {
    title: string;
    styleId: string;
    groupId: string | null;
    groupName: string | null;
  }): DemoDocument {
    const timestamp = now();
    const document: DemoDocument = {
      id: newId(),
      ...input,
      branch: 'main',
      branches: ['main'],
      blocks: templateBlocks(),
      comments: [],
      createdAt: timestamp,
      updatedAt: timestamp,
    };
    update((draft) => ({ ...draft, documents: [document, ...draft.documents] }));
    return document;
  },

  update(
    id: string,
    patch: Partial<Pick<DemoDocument, 'title' | 'blocks' | 'branch' | 'branches' | 'styleId'>>,
  ) {
    update((draft) => ({
      ...draft,
      documents: draft.documents.map((doc) => (doc.id === id ? { ...doc, ...patch, updatedAt: now() } : doc)),
    }));
  },

  remove(id: string) {
    update((draft) => ({ ...draft, documents: draft.documents.filter((doc) => doc.id !== id) }));
  },

  reply(documentId: string, commentId: string, authorName: string, text: string) {
    update((draft) => ({
      ...draft,
      documents: draft.documents.map((doc) =>
        doc.id !== documentId
          ? doc
          : {
              ...doc,
              comments: doc.comments.map((comment) =>
                comment.id !== commentId
                  ? comment
                  : {
                      ...comment,
                      replies: [...comment.replies, { id: newId(), authorName, text, createdAt: now() }],
                    },
              ),
            },
      ),
    }));
  },
};

// ---------- Стили ----------

export const demoStyles = {
  list(): DemoStyle[] {
    return [systemStyle, ...state.styles];
  },

  get(id: string): DemoStyle | undefined {
    return id === SYSTEM_STYLE_ID ? systemStyle : state.styles.find((style) => style.id === id);
  },

  /** Создаёт редактируемую копию — системный стиль изменять нельзя. */
  duplicate(sourceId: string): DemoStyle {
    const source = demoStyles.get(sourceId) ?? systemStyle;
    const copy: DemoStyle = {
      id: newId(),
      name: `${source.name} (копия)`,
      isSystem: false,
      elements: structuredClone(source.elements),
      updatedAt: now(),
    };
    update((draft) => ({ ...draft, styles: [...draft.styles, copy] }));
    return copy;
  },

  save(style: DemoStyle) {
    if (style.isSystem) throw new Error('Системный стиль нельзя изменять — создайте копию.');
    update((draft) => ({
      ...draft,
      styles: draft.styles.map((item) => (item.id === style.id ? { ...style, updatedAt: now() } : item)),
    }));
  },

  remove(id: string) {
    update((draft) => ({
      ...draft,
      styles: draft.styles.filter((style) => style.id !== id),
      // Документы удалённого стиля возвращаются к системному профилю.
      documents: draft.documents.map((doc) =>
        doc.styleId === id ? { ...doc, styleId: SYSTEM_STYLE_ID } : doc,
      ),
    }));
  },

  defaults: gostElements,
};

// ---------- Уведомления ----------

export const demoNotifications = {
  markRead(id: string) {
    update((draft) => ({
      ...draft,
      notifications: draft.notifications.map((item) => (item.id === id ? { ...item, read: true } : item)),
    }));
  },

  markAllRead() {
    update((draft) => ({
      ...draft,
      notifications: draft.notifications.map((item) => ({ ...item, read: true })),
    }));
  },
};
