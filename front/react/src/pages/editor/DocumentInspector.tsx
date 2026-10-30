import type { ReactNode } from 'react';
import { AppButton } from '../../components/app/AppButton';
import {
  ChevronDownIcon,
  ExportIcon,
  SendIcon,
  TrashIcon,
  UploadIcon,
  WandIcon,
} from '../../components/icons';
import { DocumentSharing } from './DocumentSharing';
import styles from './ServerEditorPage.module.css';

/** Правая колонка редактора: структура работы и сворачиваемая панель документа. */
export function DocumentInspector({
  documentId,
  canShare,
  inspectorOpen,
  panelOpen,
  outline,
  readOnly,
  onClose,
  onTogglePanel,
  onDelete,
}: {
  documentId: string;
  /** Владелец личного документа: ссылки доступа есть только у документов без группы. */
  canShare: boolean;
  inspectorOpen: boolean;
  /** Развёрнута ли панель документа (доступ, обсуждения, действия). */
  panelOpen: boolean;
  outline: ReactNode;
  readOnly: boolean;
  onClose: () => void;
  onTogglePanel: () => void;
  onDelete: () => void;
}) {
  return (
    <aside
      className={`${styles.side} ${inspectorOpen ? styles.sideOpen : styles.sideClosed}`}
      aria-label="Структура и панель документа"
    >
      <div className={styles.inspectorHeader}>
        <strong>Структура работы</strong>
        <button type="button" aria-label="Скрыть правую панель" onClick={onClose}>
          ×
        </button>
      </div>
      {outline}

      <button
        type="button"
        className={styles.panelToggle}
        aria-expanded={panelOpen}
        aria-controls="document-panel"
        onClick={onTogglePanel}
      >
        Панель документа
        <ChevronDownIcon size={16} stroke="currentColor" />
      </button>
      {panelOpen && (
        <div id="document-panel" className={styles.panelBody}>
          {canShare && <DocumentSharing documentId={documentId} />}

          <div className={styles.actions}>
            <span className={styles.sideTitle}>Обсуждения</span>
            <p className={styles.actionsHint}>
              Здесь появятся комментарии к выделенным фрагментам. Серверное обсуждение пока недоступно.
            </p>
          </div>

          <div className={styles.actions}>
            <span className={styles.sideTitle}>Действия</span>
            <AppButton
              size="sm"
              disabled
              icon={<SendIcon size={15} stroke="currentColor" />}
              title="Запросы на проверку появятся с GROUP-10 #93"
            >
              Запросить проверку
            </AppButton>
            <AppButton
              size="sm"
              disabled
              icon={<WandIcon size={15} stroke="currentColor" />}
              title="Серверный движок оформления — DOC-6 #100"
            >
              Автоформатирование
            </AppButton>
            <AppButton
              size="sm"
              disabled
              icon={<UploadIcon size={15} stroke="currentColor" />}
              title="Импорт DOCX с отчётом — DOC-8 #62"
            >
              Импорт DOCX
            </AppButton>
            <AppButton
              size="sm"
              disabled
              icon={<ExportIcon size={15} stroke="currentColor" />}
              title="Серверный предпросмотр и PDF — DOC-9 #102"
            >
              Экспорт PDF
            </AppButton>
            <p className={styles.actionsHint}>
              Вид страницы в редакторе приблизительный: итоговое оформление задаёт серверный DOCX. Документ
              редактирует один человек одновременно — при параллельных правках сохранится последняя версия.
            </p>
            {!readOnly && (
              <AppButton
                size="sm"
                variant="danger"
                icon={<TrashIcon size={15} stroke="currentColor" />}
                onClick={onDelete}
              >
                Удалить документ
              </AppButton>
            )}
          </div>
        </div>
      )}
    </aside>
  );
}
