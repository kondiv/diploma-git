import { Modal } from '../../components/ui/Modal';
import type { LegalDocument } from '../../content/legal/documents';
import { LegalDocumentView } from './LegalDocumentView';
import styles from './LegalDocumentDialog.module.css';

interface LegalDocumentDialogProps {
  document: LegalDocument;
  onClose: () => void;
}

const TITLE_ID = 'legal-document-title';

/** Просмотр документа вне процесса согласия — например, по ссылке в футере. */
export function LegalDocumentDialog({ document, onClose }: LegalDocumentDialogProps) {
  return (
    <Modal labelledBy={TITLE_ID} onClose={onClose}>
      <header className={styles.header}>
        <h2 id={TITLE_ID} className={styles.title}>
          {document.title}
        </h2>
        <button type="button" className={styles.close} onClick={onClose} aria-label="Закрыть">
          <svg width="18" height="18" viewBox="0 0 24 24" fill="none" aria-hidden="true">
            <path d="M6 6l12 12M18 6L6 18" stroke="currentColor" strokeWidth="2" strokeLinecap="round" />
          </svg>
        </button>
      </header>
      <div className={styles.body}>
        <LegalDocumentView document={document} />
      </div>
    </Modal>
  );
}
