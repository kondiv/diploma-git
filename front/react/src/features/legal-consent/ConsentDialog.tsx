import { useState } from 'react';
import { ArrowRightIcon, CheckIcon, DocumentIcon } from '../../components/icons';
import { Modal } from '../../components/ui/Modal';
import { legalDocuments } from '../../content/legal/documents';
import { LegalDocumentView } from './LegalDocumentView';
import styles from './ConsentDialog.module.css';

interface ConsentDialogProps {
  onAccept: () => void;
}

const TITLE_ID = 'legal-consent-title';

/**
 * Блокирующее окно с тремя документами: пользователь читает каждый
 * и отмечает согласие. Кнопка продолжения активна только при всех отметках.
 */
export function ConsentDialog({ onAccept }: ConsentDialogProps) {
  const [accepted, setAccepted] = useState<Record<string, boolean>>({});
  // Идентификатор документа, открытого на чтение; null — список документов.
  const [openedId, setOpenedId] = useState<string | null>(null);

  const openedDocument = legalDocuments.find((doc) => doc.id === openedId) ?? null;
  const allAccepted = legalDocuments.every((doc) => accepted[doc.id]);
  const acceptedCount = legalDocuments.filter((doc) => accepted[doc.id]).length;

  const toggle = (id: string) => {
    setAccepted((previous) => ({ ...previous, [id]: !previous[id] }));
  };

  if (openedDocument) {
    const isAccepted = Boolean(accepted[openedDocument.id]);
    return (
      <Modal labelledBy={TITLE_ID} onClose={() => setOpenedId(null)}>
        <header className={styles.readerHeader}>
          <button type="button" className={styles.back} onClick={() => setOpenedId(null)}>
            <ArrowRightIcon size={16} className={styles.backIcon} />К списку документов
          </button>
          <h2 id={TITLE_ID} className={styles.readerTitle}>
            {openedDocument.title}
          </h2>
        </header>

        <div className={styles.readerBody}>
          <LegalDocumentView document={openedDocument} />
        </div>

        <footer className={styles.readerFooter}>
          <label className={styles.inlineCheckbox}>
            <input
              type="checkbox"
              className={styles.checkboxInput}
              checked={isAccepted}
              onChange={() => toggle(openedDocument.id)}
            />
            <span className={styles.checkboxBox} aria-hidden="true">
              <CheckIcon size={13} stroke="#FFFFFF" strokeWidth={3} />
            </span>
            {openedDocument.checkboxLabel}
          </label>
          <button type="button" className={styles.secondaryButton} onClick={() => setOpenedId(null)}>
            Готово
          </button>
        </footer>
      </Modal>
    );
  }

  return (
    <Modal labelledBy={TITLE_ID}>
      <header className={styles.header}>
        <div className={`${styles.headerIcon} grad-bg`}>
          <DocumentIcon size={20} stroke="#FFFFFF" />
        </div>
        <h2 id={TITLE_ID} className={styles.title}>
          Прежде чем продолжить
        </h2>
        <p className={styles.subtitle}>
          Ознакомьтесь с документами и подтвердите согласие — без этого использование BranchEd невозможно.
        </p>
      </header>

      <div className={styles.body}>
        <ul className={styles.documents}>
          {legalDocuments.map((doc) => {
            const isAccepted = Boolean(accepted[doc.id]);
            return (
              <li key={doc.id} className={isAccepted ? styles.documentCardAccepted : styles.documentCard}>
                <label className={styles.checkbox}>
                  <input
                    type="checkbox"
                    className={styles.checkboxInput}
                    checked={isAccepted}
                    onChange={() => toggle(doc.id)}
                  />
                  <span className={styles.checkboxBox} aria-hidden="true">
                    <CheckIcon size={13} stroke="#FFFFFF" strokeWidth={3} />
                  </span>
                  <span className={styles.checkboxText}>
                    <span className={styles.documentTitle}>{doc.shortTitle}</span>
                    <span className={styles.documentLabel}>{doc.checkboxLabel}</span>
                  </span>
                </label>
                <button type="button" className={styles.readButton} onClick={() => setOpenedId(doc.id)}>
                  Читать
                  <ArrowRightIcon size={15} />
                </button>
              </li>
            );
          })}
        </ul>
      </div>

      <footer className={styles.footer}>
        <span className={styles.progress}>
          Отмечено {acceptedCount} из {legalDocuments.length}
        </span>
        <button type="button" className={styles.acceptButton} onClick={onAccept} disabled={!allAccepted}>
          Принять и продолжить
        </button>
      </footer>
    </Modal>
  );
}
