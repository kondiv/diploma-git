import { useState } from 'react';
import { Link } from 'react-router';
import { templatesApi } from '../../api/documentTemplates';
import type { DocumentSection, DocumentTemplate } from '../../api/models/documentTemplates';
import { stylesApi } from '../../api/documents';
import { usersApi } from '../../api/users';
import { errorMessage } from '../../api/client';
import { useApiQuery } from '../../api/useApiQuery';
import { useCurrentUser } from '../../auth/currentUserContext';
import { PageHeader } from '../../components/app/PageHeader';
import { Panel } from '../../components/app/Panel';
import { AppButton } from '../../components/app/AppButton';
import { Field, TextInput } from '../../components/app/Field';
import { ErrorState, LoadingState } from '../../components/app/StateViews';
import { TemplateSectionsEditor } from './TemplateSectionsEditor';

const initialSections = (): DocumentSection[] => [
  { key: 'contents', title: 'СОДЕРЖАНИЕ', kind: 'TableOfContents', required: true, repeatable: false, children: [] },
  { key: 'introduction', title: 'ВВЕДЕНИЕ', kind: 'Structural', required: true, repeatable: false, children: [] },
  { key: 'chapter-one', title: 'Теоретическая часть', kind: 'Chapter', headingLevel: 1, required: true, repeatable: false, children: [] },
];
function flatten(sections: DocumentSection[], depth = 1): DocumentSection[] {
  return sections.flatMap((section) => [
    ...(section.kind === 'TitlePage' ? [] : [{ ...section, headingLevel: section.kind === 'Chapter' ? section.headingLevel ?? Math.min(depth, 9) : null, children: [] }]),
    ...flatten(section.children, depth + 1),
  ]);
}

export function TemplatesPage() {
  const { user } = useCurrentUser();
  const [groupId, setGroupId] = useState('');
  const query = useApiQuery(async (signal) => {
    const [templates, styles, groups] = await Promise.all([templatesApi.list(groupId || null, signal), groupId ? stylesApi.listForGroup(groupId, signal) : stylesApi.list(signal), usersApi.getGroups(user.id, signal)]);
    return { templates, styles, groups };
  }, [groupId, user.id]);
  const [editing, setEditing] = useState<string | null>(null);
  const [name, setName] = useState('Мой шаблон');
  const [styleId, setStyleId] = useState('');
  const [sections, setSections] = useState<DocumentSection[]>(initialSections);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  if (query.error) return <ErrorState error={query.error} title="Не удалось загрузить шаблоны" onRetry={query.reload} />;
  if (!query.data) return <LoadingState label="Загружаем шаблоны…" />;
  const membership = query.data.groups.find((group) => group.groupId === groupId);
  const canManage = !groupId || Boolean(membership?.isAdmin || membership?.role === 'Manager');
  const selectedStyle = query.data.styles.some((style) => style.id === styleId) ? styleId : query.data.styles[0]?.id ?? '';
  const load = (template: DocumentTemplate, copy: boolean) => {
    setEditing(copy ? null : template.id); setName(template.name + (copy ? ' (копия)' : ''));
    setStyleId(template.styleId); setSections(flatten(template.structure.sections)); setError(null);
  };
  const save = async () => {
    setSaving(true); setError(null);
    try {
      const input = { name: name.trim(), styleId: selectedStyle, structure: { schemaVersion: 1, sections } };
      const saved = editing ? await templatesApi.update(editing, input) : await templatesApi.create(groupId || null, input);
      setEditing(saved.id); query.reload();
    } catch (reason) { setError(errorMessage(reason)); } finally { setSaving(false); }
  };
  return <>
    <PageHeader title="Шаблоны документов" description="Задайте порядок разделов и уровни заголовков. При создании документа структура будет заполнена автоматически."
      actions={<AppButton to="/app/documents/new">Создать документ</AppButton>} />
    <Field label="Пространство">{(id) => <select id={id} value={groupId} onChange={(event) => { setGroupId(event.target.value); setEditing(null); setStyleId(''); setSections(initialSections()); }}>
      <option value="">Личное</option>{query.data!.groups.map((group) => <option key={group.groupId} value={group.groupId}>{group.groupName}</option>)}
    </select>}</Field>
    <Panel title="Сохранённые шаблоны">
      {query.data.templates.map((template) => <div key={template.id} style={{ display: 'flex', gap: 12, padding: 8 }}>
        <span>{template.name}</span>{canManage && <>
          {!template.isSystem && <button onClick={() => load(template, false)}>Изменить</button>}
          <button onClick={() => load(template, true)}>Создать копию</button>
        </>}
      </div>)}
    </Panel>
    {canManage && <Panel title={editing ? 'Изменение шаблона' : 'Новый шаблон'}>
      <form onSubmit={(event) => { event.preventDefault(); void save(); }}>
        <fieldset disabled={saving}>
          <Field label="Название шаблона">{(id) => <TextInput id={id} value={name} maxLength={200} onChange={(event) => setName(event.target.value)} />}</Field>
          <Field label="Стиль">{(id) => <select id={id} value={selectedStyle} onChange={(event) => setStyleId(event.target.value)}>
            {query.data!.styles.map((style) => <option key={style.id} value={style.id}>{style.name}</option>)}
          </select>}</Field>
          <p>Оформление уровней 5–9 можно предварительно настроить в <Link to="/app/styles">стиле</Link>.</p>
          <TemplateSectionsEditor sections={sections} onChange={setSections} />
          {error && <p role="alert">{error}</p>}
          <AppButton type="submit" variant="primary" disabled={!name.trim() || !sections.length || !selectedStyle}>Сохранить шаблон</AppButton>{' '}
          <AppButton onClick={() => { setEditing(null); setName('Мой шаблон'); setSections(initialSections()); }}>Новый шаблон</AppButton>
        </fieldset>
      </form>
    </Panel>}
  </>;
}
