import { SYSTEM_STYLE_ID, gostElements, systemStyle } from './styleDefaults';
import type { DemoDocument, DemoStyle } from './types';

/**
 * Локальные черновики и стили, созданные до подключения API документов.
 * Данные лежат в localStorage отдельно для каждого пользователя и на сервер не отправляются;
 * модуль сохранён, чтобы такие черновики не пропали молча. Новые документы создаются на сервере.
 */

interface DemoState {
  documents: DemoDocument[];
  styles: DemoStyle[];
}

const STORAGE_PREFIX = 'branched:demo:';

let ownerId: string | null = null;
let state: DemoState = { documents: [], styles: [] };
const listeners = new Set<() => void>();

const now = () => new Date().toISOString();
const newId = () => crypto.randomUUID();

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
    // Новым пользователям демо-пример не создаётся: документы теперь хранятся на сервере.
    state = raw ? (JSON.parse(raw) as DemoState) : { documents: [], styles: [] };
  } catch {
    state = { documents: [], styles: [] };
  }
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

