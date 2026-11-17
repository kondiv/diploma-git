import { useEffect, useState } from 'react';
import { apiRequest, errorMessage } from '../../api/client';
import type { DocumentStyle, DocumentStyleDefinition } from '../../api/documents';
import styles from './StyleEditorPage.module.css';

/** Образец, его форматирование, нумерацию и страницы полностью строит сервер. */
export function StylePreview({ definition }: {
  stored: DocumentStyle;
  definition: DocumentStyleDefinition;
  section: string;
}) {
  const [html, setHtml] = useState('');
  const [error, setError] = useState<string | null>(null);
  useEffect(() => {
    const abort = new AbortController();
    const timer = window.setTimeout(() => {
      apiRequest<{ html: string }>('/api/v1/document-styles/preview', {
        method: 'POST', body: { definition }, signal: abort.signal,
      }).then(result => { setHtml(result.html); setError(null); }).catch(reason => {
        if (!abort.signal.aborted) setError(errorMessage(reason));
      });
    }, 250);
    return () => { window.clearTimeout(timer); abort.abort(); };
  }, [definition]);
  return <div className={styles.preview}>
    <strong>Предпросмотр</strong>
    {error && <p role="alert">{error}</p>}
    {!html && !error && <p role="status">Сервер рассчитывает образец…</p>}
    <div inert style={{ zoom: 0.45 }} dangerouslySetInnerHTML={{ __html: html }} />
  </div>;
}
