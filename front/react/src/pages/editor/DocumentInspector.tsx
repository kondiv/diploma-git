import { useEffect } from 'react';
import { AppButton } from '../../components/app/AppButton';
import { ExportIcon, SendIcon, TrashIcon, UploadIcon, WandIcon } from '../../components/icons';
import { DocumentSharing } from './DocumentSharing';
import styles from './ServerEditorPage.module.css';

/**
 * Панель документа: доступ, обсуждения и действия. Открывается кнопкой в шапке документа
 * поверх листа и не занимает место в раскладке редактора.
 */
export function DocumentInspector({
  documentId,
  canShare,
  open,
  readOnly,
  onClose,
  onDelete,
}: {
  documentId: string;
  /** Владелец личного документа: ссылки доступа есть только у документов без группы. */
  canShare: boolean;
  open: boolean;
  readOnly: boolean;
  onClose: () => void;
  onDelete: () => void;
}) {
  useEffect(() => {
    if (!open) return;
    const handleKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') onClose();
    };
    document.addEventListener('keydown', handleKey);
    return () => document.removeEventListener('keydown', handleKey);
  }, [open, onClose]);

  if (!open) return null;

  return (
    <>
      <button
        type="button"
        className={styles.drawerBackdrop}
        aria-label="Закрыть панель документа"
        onClick={onClose}
      />
      <aside id="document-panel" className={styles.drawer} aria-label="Панель документа">
        <div className={styles.inspectorHeader}>
          <strong>Панель документа</strong>
          <button type="button" aria-label="Закрыть панель документа" onClick={onClose}>
            ×
          </button>
        </div>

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
            to="/app/documents/import"
            icon={<UploadIcon size={15} stroke="currentColor" />}
            title="Создать новый документ из файла .docx"
          >
            Загрузить DOCX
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
      </aside>
    </>
  );
}
