// Запрашивает карту страниц для текущего снимка и отбрасывает ответы от старых правок.
import { useEffect, useRef, useState } from 'react';
import { documentsApi } from '../../api/documents';
import { errorMessage, isAbortError } from '../../api/client';
import type { DocumentLayout } from '../../api/models/documentLayout';
import type { DocumentBlock } from '../../demo/types';
import { toLayoutContent } from '../../documents/layoutContent';

export function useServerDocumentLayout(
  documentId: string,
  blocks: DocumentBlock[],
  readOnly: boolean,
  styleRevision: unknown,
) {
  const initial = useRef(blocks);
  const previousStructure = useRef('');
  const [result, setResult] = useState<{
    layout: DocumentLayout;
    source: DocumentBlock[];
    styleRevision: unknown;
  } | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    const structure = blocks.map((block) => `${block.id}:${block.type}`).join('|');
    const structureChanged = previousStructure.current !== structure;
    previousStructure.current = structure;
    const controller = new AbortController();
    const timer = window.setTimeout(
      async () => {
        try {
          const draft = !readOnly && blocks !== initial.current ? toLayoutContent(blocks) : undefined;
          const layout = await documentsApi.layout(documentId, draft, controller.signal);
          if (!controller.signal.aborted) {
            setResult({ layout, source: blocks, styleRevision });
            setError(null);
          }
        } catch (reason) {
          if (!controller.signal.aborted && !isAbortError(reason)) {
            setError(errorMessage(reason));
          }
        }
      },
      structureChanged ? 0 : 250,
    );

    return () => {
      window.clearTimeout(timer);
      controller.abort();
    };
  }, [documentId, blocks, readOnly, styleRevision, attempt]);

  return {
    result,
    error,
    pending: result?.source !== blocks || result?.styleRevision !== styleRevision,
    retry: () => setAttempt((value) => value + 1),
  };
}
