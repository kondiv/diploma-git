// Показывает настройки выбранного блока и документа.
import { AppButton } from '../../components/app/AppButton';
import { ExportIcon, SendIcon, TrashIcon, UploadIcon, WandIcon } from '../../components/icons';
import styles from './ServerEditorPage.module.css';

export function DocumentInspector({
  inspectorOpen,
  readOnly,
  onClose,
  onDelete,
  allowImport,
}: {
  inspectorOpen: boolean;
  allowImport: boolean;
  readOnly: boolean;
  onClose: () => void;
  onDelete: () => void;
}) {
  return (
    <aside className={`${styles.side} ${inspectorOpen ? styles.sideOpen : styles.sideClosed}`}>
      <div className={styles.inspectorHeader}>
        <strong>Панель документа</strong>
        <button type="button" aria-label="Закрыть панель документа" onClick={onClose}>
          ×
        </button>
      </div>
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
        {allowImport && (
          <AppButton
            size="sm"
            to="/app/documents/new"
            icon={<UploadIcon size={15} stroke="currentColor" />}
            title="Загрузить новый DOCX в личное пространство"
          >
            Импорт DOCX
          </AppButton>
        )}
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
  );
}
