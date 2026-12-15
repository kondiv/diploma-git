import { useState } from 'react';
import { AppButton } from '../../components/app/AppButton';
import dialogStyles from '../../components/app/ConfirmDialog.module.css';
import { usePopover } from '../../components/app/usePopover';
import { Modal } from '../../components/ui/Modal';
import { ChevronDownIcon, CommitIcon, ExportIcon, PeopleIcon, SendIcon } from '../../components/icons';
import { DocumentSharing } from './DocumentSharing';
import { DocumentVersions } from './DocumentVersions';
import styles from './ServerEditorPage.module.css';

const SHARE_TITLE_ID = 'document-share-title';
const REVIEW_TITLE_ID = 'document-review-title';

/**
 * Действия в шапке документа: доступ, скачивание, коммит и — для документа группы — отправка на проверку.
 * Проверки и PDF ждут серверного API: кнопки есть, но недоступные действия выключены с пояснением.
 */
export function DocumentHeaderActions({
  documentId,
  documentTitle,
  draftSha256,
  draftPending,
  canShare,
  isGroupDocument,
  readOnly,
  downloading,
  onDownloadDocx,
}: {
  documentId: string;
  documentTitle: string;
  draftSha256: string;
  draftPending: boolean;
  /** Владелец личного документа: ссылки доступа есть только у документов без группы. */
  canShare: boolean;
  isGroupDocument: boolean;
  readOnly: boolean;
  downloading: boolean;
  onDownloadDocx: () => void;
}) {
  const { open: downloadOpen, toggle: toggleDownload, close: closeDownload, ref: downloadRef } = usePopover();
  const [historyOpen, setHistoryOpen] = useState(false);
  const [shareOpen, setShareOpen] = useState(false);
  const [reviewOpen, setReviewOpen] = useState(false);

  return (
    <>
      {canShare && (
        <AppButton size="sm" variant="ghost" icon={<PeopleIcon size={15} stroke="currentColor" />}
          aria-haspopup="dialog" onClick={() => setShareOpen(true)}>
          Доступ
        </AppButton>
      )}

      <div className={styles.menuWrap} ref={downloadRef}>
        <AppButton size="sm" icon={<ExportIcon size={15} stroke="currentColor" />} loading={downloading}
          aria-haspopup="menu" aria-expanded={downloadOpen} onClick={toggleDownload}>
          Скачать <ChevronDownIcon size={13} stroke="currentColor" />
        </AppButton>
        {downloadOpen && (
          <div className={`${styles.menu} ${styles.menuEnd}`} role="menu">
            <button type="button" role="menuitem" className={styles.menuItem}
              onClick={() => { closeDownload(); onDownloadDocx(); }}>
              Word (.docx)
            </button>
            <button type="button" role="menuitem" className={styles.menuItem} disabled
              title="Экспорт в PDF появится вместе с серверным предпросмотром (DOC-9 #102)">
              PDF — скоро
            </button>
          </div>
        )}
      </div>

      <AppButton size="sm" variant={isGroupDocument ? 'secondary' : 'primary'}
        icon={<CommitIcon size={15} stroke="currentColor" />}
        aria-haspopup="dialog" onClick={() => setHistoryOpen(true)}>
        История версий
      </AppButton>
      {historyOpen && (
        <DocumentVersions documentId={documentId} documentTitle={documentTitle}
          draftSha256={draftSha256} draftPending={draftPending} readOnly={readOnly}
          onClose={() => setHistoryOpen(false)} />
      )}
      {isGroupDocument && (
        <AppButton size="sm" variant="primary" disabled={readOnly} icon={<SendIcon size={15} stroke="#FFFFFF" />}
          aria-haspopup="dialog" onClick={() => setReviewOpen(true)}>
          На проверку
        </AppButton>
      )}

      {shareOpen && (
        <Modal labelledBy={SHARE_TITLE_ID} onClose={() => setShareOpen(false)} className={dialogStyles.dialog}>
          <div className={dialogStyles.body}>
            <h2 id={SHARE_TITLE_ID} className={dialogStyles.title}>Доступ к документу</h2>
            <DocumentSharing documentId={documentId} hideTitle />
          </div>
          <footer className={dialogStyles.footer}>
            <AppButton variant="primary" onClick={() => setShareOpen(false)}>Готово</AppButton>
          </footer>
        </Modal>
      )}

      {reviewOpen && (
        <Modal labelledBy={REVIEW_TITLE_ID} onClose={() => setReviewOpen(false)} className={dialogStyles.dialog}>
          <div className={dialogStyles.body}>
            <h2 id={REVIEW_TITLE_ID} className={dialogStyles.title}>Отправить на проверку?</h2>
            <p className={dialogStyles.description}>
              Отправляя документ на проверку, вы фиксируете текущую версию документа, которая будет доступна
              проверяющим и участникам группы.
            </p>
            <p className={styles.actionsHint}>
              Отправка станет доступна вместе с API запросов на проверку (GROUP-10 #93).
            </p>
          </div>
          <footer className={dialogStyles.footer}>
            <AppButton variant="ghost" onClick={() => setReviewOpen(false)}>Отмена</AppButton>
            <AppButton variant="primary" disabled icon={<SendIcon size={15} stroke="#FFFFFF" />}>
              Отправить на проверку
            </AppButton>
          </footer>
        </Modal>
      )}
    </>
  );
}
