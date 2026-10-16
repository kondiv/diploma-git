import { useCallback, useState } from 'react';
import { LEGAL_DOCUMENTS_VERSION, legalDocuments } from '../../content/legal/documents';

const STORAGE_KEY = 'branched:legal-consent';

interface StoredConsent {
  /** Версия комплекта документов, с которой пользователь согласился. */
  version: number;
  /** Момент согласия в формате ISO 8601. */
  acceptedAt: string;
  /** Идентификаторы принятых документов. */
  documents: string[];
}

function hasStoredConsent(): boolean {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (!raw) return false;
    const parsed: unknown = JSON.parse(raw);
    if (typeof parsed !== 'object' || parsed === null) return false;
    const consent = parsed as Partial<StoredConsent>;
    if (consent.version !== LEGAL_DOCUMENTS_VERSION) return false;
    if (!Array.isArray(consent.documents)) return false;
    // Согласие действительно, только если приняты все актуальные документы.
    const accepted = new Set(consent.documents);
    return legalDocuments.every((doc) => accepted.has(doc.id));
  } catch {
    // Приватный режим или отключённое хранилище — просто спросим согласие снова.
    return false;
  }
}

/**
 * Состояние согласия с юридическими документами.
 *
 * Согласие хранится локально в браузере: серверная фиксация появится вместе
 * с соответствующим API бэкенда.
 */
export function useLegalConsent() {
  // Хранилище читаем один раз при инициализации, чтобы окно не мигало у согласившихся.
  const [hasConsent, setHasConsent] = useState(hasStoredConsent);

  const accept = useCallback(() => {
    const consent: StoredConsent = {
      version: LEGAL_DOCUMENTS_VERSION,
      acceptedAt: new Date().toISOString(),
      documents: legalDocuments.map((doc) => doc.id),
    };
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify(consent));
    } catch {
      // Если сохранить не удалось, согласие действует до конца текущей сессии.
    }
    setHasConsent(true);
  }, []);

  return { hasConsent, accept };
}
