import { useCallback, useMemo, useState, type ReactNode } from 'react';
import { legalDocuments } from '../../content/legal/documents';
import { ConsentDialog } from './ConsentDialog';
import { LegalDialogContext } from './legalDialogContext';
import { LegalDocumentDialog } from './LegalDocumentDialog';
import { useLegalConsent } from './useLegalConsent';

interface LegalProviderProps {
  children: ReactNode;
}

/**
 * Показывает окно согласия при первом открытии сайта и даёт остальным компонентам
 * возможность открыть любой документ на чтение (ссылки в футере).
 */
export function LegalProvider({ children }: LegalProviderProps) {
  const { hasConsent, accept } = useLegalConsent();
  const [openedId, setOpenedId] = useState<string | null>(null);

  const openDocument = useCallback((id: string) => setOpenedId(id), []);
  const value = useMemo(() => ({ openDocument }), [openDocument]);

  const openedDocument = legalDocuments.find((doc) => doc.id === openedId) ?? null;
  const needsConsent = !hasConsent;

  return (
    <LegalDialogContext.Provider value={value}>
      {children}
      {needsConsent && <ConsentDialog onAccept={accept} />}
      {/* Просмотр по ссылке доступен только когда окно согласия не перекрывает страницу. */}
      {!needsConsent && openedDocument && (
        <LegalDocumentDialog document={openedDocument} onClose={() => setOpenedId(null)} />
      )}
    </LegalDialogContext.Provider>
  );
}
