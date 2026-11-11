import { useState } from 'react';
import { useNavigate } from 'react-router';
import { errorMessage } from '../../api/client';
import { documentsApi, stylesApi } from '../../api/documents';
import { useApiQuery } from '../../api/useApiQuery';
import { AppButton } from '../../components/app/AppButton';
import { Field, TextInput } from '../../components/app/Field';
import { PageHeader } from '../../components/app/PageHeader';
import { Panel } from '../../components/app/Panel';
import { useToast } from '../../components/app/toastContext';
import styles from './CreateDocumentPage.module.css';

/** Браузер передаёт исходный файл. DOCX, структуру и стиль разбирает сервер. */
export function ImportDocumentPage() {
  const navigate = useNavigate();
  const toast = useToast();
  const [file, setFile] = useState<File | null>(null);
  const [title, setTitle] = useState('');
  const [styleName, setStyleName] = useState('');
  const [styleId, setStyleId] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const list = useApiQuery(signal => stylesApi.list(signal), []);

  const submit = async () => {
    if (!file) return;
    setSubmitting(true);
    setError(null);
    try {
      const document = await documentsApi.importFile(file, styleId || null, title, styleName);
      toast.show(`Документ «${document.title}» загружен.`);
      navigate(`/app/documents/${document.id}`);
    } catch (reason) {
      setError(errorMessage(reason));
      setSubmitting(false);
    }
  };
  return <form onSubmit={event => { event.preventDefault(); void submit(); }}>
    <PageHeader back={{ to: '/app', label: 'Мои файлы' }} eyebrow="Загрузка"
      title="Загрузка документа" description="Сервер прочитает исходный DOCX и сохранит его структуру и оформление." />
    <div className={styles.layout}>
      <Panel title="Файл">
        <input type="file" aria-label="Документ Word" accept=".docx" disabled={submitting}
          onChange={event => setFile(event.target.files?.[0] ?? null)} />
        {file && <p>{file.name}</p>}
        <Field label="Название" hint="Пусто — сервер возьмёт название файла.">
          {id => <TextInput id={id} value={title} onChange={event => setTitle(event.target.value)} />}
        </Field>
      </Panel>
      <Panel title="Оформление">
        <Field label="Стиль">
          {id => <select id={id} value={styleId} onChange={event => setStyleId(event.target.value)}>
            <option value="">Создать стиль на основе документа</option>
            {list.data?.filter(style => style.isSystem || style.groupId === null).map(style =>
              <option key={style.id} value={style.id}>{style.name}</option>)}
          </select>}
        </Field>
        {!styleId && <Field label="Название нового стиля" hint="Пусто — сервер создаст название автоматически.">
          {id => <TextInput id={id} value={styleName} onChange={event => setStyleName(event.target.value)} />}
        </Field>}
        {list.error != null && <p role="alert">{errorMessage(list.error)}</p>}
      </Panel>
    </div>
    <div className={styles.footer}>
      {error && <p role="alert">{error}</p>}
      <AppButton to="/app" variant="ghost">Отмена</AppButton>
      <AppButton type="submit" variant="primary" disabled={!file || submitting} loading={submitting}>Загрузить документ</AppButton>
    </div>
  </form>;
}
