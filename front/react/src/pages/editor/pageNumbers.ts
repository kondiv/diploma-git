import { createContext, useContext } from 'react';

/**
 * Номер страницы, на которой начинается блок (`blockId` → отображаемый номер с учётом нумерации стиля).
 * Заполняет PagedDocument после каждого расчёта листов; оглавление читает отсюда номера страниц.
 */
export const PageNumbersContext = createContext<ReadonlyMap<string, string>>(new Map());

export const usePageNumbers = () => useContext(PageNumbersContext);
