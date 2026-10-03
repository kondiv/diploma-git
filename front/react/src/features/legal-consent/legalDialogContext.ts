import { createContext, useContext } from 'react';

interface LegalDialogValue {
  /** Открыть документ на чтение по его идентификатору. */
  openDocument: (id: string) => void;
}

export const LegalDialogContext = createContext<LegalDialogValue | null>(null);

/** Доступ к просмотру юридических документов из любой части страницы. */
export function useLegalDialog(): LegalDialogValue {
  const value = useContext(LegalDialogContext);
  if (!value) {
    throw new Error('useLegalDialog можно использовать только внутри LegalProvider');
  }
  return value;
}
