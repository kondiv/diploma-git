/**
 * Модели разделов, для которых в бэкенде ещё нет API: документы, стили, комментарии, уведомления.
 * Форма данных следует принятым требованиям (`docs/product-requirements.md`,
 * `docs/style-profile-gost-7-32-2017.md`), но это не контракт сервера.
 */

/** Семантические блоки редактора: тип определяет оформление, а не ручное форматирование. */
export type BlockType =
  | 'heading-1'
  | 'heading-2'
  | 'heading-3'
  | 'body'
  | 'numbered-list'
  | 'unordered-list'
  | 'bibliography-item'
  | 'figure-caption';

export interface DocumentBlock {
  id: string;
  type: BlockType;
  text: string;
}

export interface DocumentComment {
  id: string;
  blockId: string;
  authorName: string;
  text: string;
  createdAt: string;
  /** Закрыть комментарий может только автор-проверяющий (см. требования). */
  resolved: boolean;
  replies: { id: string; authorName: string; text: string; createdAt: string }[];
}

export interface DemoDocument {
  id: string;
  title: string;
  styleId: string;
  /** Групповое пространство; `null` — личный документ. */
  groupId: string | null;
  groupName: string | null;
  branch: string;
  branches: string[];
  blocks: DocumentBlock[];
  comments: DocumentComment[];
  createdAt: string;
  updatedAt: string;
}

// ---------- Стили ----------

export type StyleElementKey =
  | 'heading-1'
  | 'heading-2'
  | 'heading-3'
  | 'body'
  | 'numbered-list'
  | 'unordered-list'
  | 'bibliography-item'
  | 'figure-caption';

export type Alignment = 'left' | 'center' | 'right' | 'justify';

export interface ElementFormat {
  fontFamily: string;
  /** Кегль, pt. */
  fontSize: number;
  bold: boolean;
  italic: boolean;
  underline: boolean;
  uppercase: boolean;
  alignment: Alignment;
  /** Межстрочный интервал (множитель). */
  lineSpacing: number;
  /** Интервалы до/после, pt. */
  spaceBefore: number;
  spaceAfter: number;
  /** Отступ слева, мм. */
  indentLeft: number;
  /** Отступ первой строки, мм. */
  firstLineIndent: number;
  /** Разрыв страницы перед блоком. */
  pageBreakBefore: boolean;
  /** Автоматическая нумерация блока (заголовки, списки, источники). */
  autoNumber: boolean;
}

export interface DemoStyle {
  id: string;
  name: string;
  /** Системный стиль нельзя изменять — только дублировать. */
  isSystem: boolean;
  elements: Record<StyleElementKey, ElementFormat>;
  updatedAt: string;
}

// ---------- Уведомления ----------

export interface DemoNotification {
  id: string;
  title: string;
  text: string;
  documentId: string | null;
  createdAt: string;
  read: boolean;
}
