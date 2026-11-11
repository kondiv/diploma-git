import { useState } from 'react';
import { Link, useLocation } from 'react-router';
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
import { Badge } from '../../components/app/Badge';
import { Field, Select, TextInput } from '../../components/app/Field';
import { ErrorState, LoadingState } from '../../components/app/StateViews';
import { useToast } from '../../components/app/toastContext';
import { BookmarkIcon, CopyIcon, PenIcon } from '../../components/icons';
import { TemplateSectionsEditor } from './TemplateSectionsEditor';
import styles from './TemplatesPage.module.css';

const initialSections = (): DocumentSection[] => [
  {
    key: 'contents',
    title: 'СОДЕРЖАНИЕ',
    kind: 'TableOfContents',
    required: true,
    repeatable: false,
    children: [],
  },
  {
    key: 'introduction',
    title: 'ВВЕДЕНИЕ',
    kind: 'Structural',
    required: true,
    repeatable: false,
    children: [],
  },
  {
    key: 'chapter-one',
    title: 'Теоретическая часть',
    kind: 'Chapter',
    headingLevel: 1,
    required: true,
    repeatable: false,
    children: [],
  },
];
function flatten(sections: DocumentSection[], depth = 1): DocumentSection[] {
  return sections.flatMap((section) => [
    ...(section.kind === 'TitlePage'
      ? []
      : [
          {
            ...section,
            headingLevel: section.kind === 'Chapter' ? (section.headingLevel ?? Math.min(depth, 9)) : null,
            children: [],
          },
        ]),
    ...flatten(section.children, depth + 1),
  ]);
}

/** Титульный лист разделом не считается — так же, как в карточках шаблонов при создании документа. */
function countSections(sections: DocumentSection[]): number {
  return sections.reduce(
    (total, section) => total + (section.kind === 'TitlePage' ? 0 : 1) + countSections(section.children),
    0,
  );
}

export function TemplatesPage() {
  const { user } = useCurrentUser();
  const toast = useToast();
  // Пришли из формы создания документа — «назад» возвращает в неё с тем же пространством.
  const state = useLocation().state as { returnTo?: unknown } | null;
  const returnTo =
    typeof state?.returnTo === 'string' && state.returnTo.startsWith('/app/documents/new') ? state.returnTo : null;
  const [groupId, setGroupId] = useState('');
  const query = useApiQuery(
    async (signal) => {
      const [templates, styles, groups] = await Promise.all([
        templatesApi.list(groupId || null, signal),
        groupId ? stylesApi.listForGroup(groupId, signal) : stylesApi.list(signal),
        usersApi.getGroups(user.id, signal),
      ]);
      return { templates, styles, groups };
    },
    [groupId, user.id],
  );
  const [editing, setEditing] = useState<string | null>(null);
  const [name, setName] = useState('Мой шаблон');
  const [styleId, setStyleId] = useState('');
  const [sections, setSections] = useState<DocumentSection[]>(initialSections);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  if (query.error)
    return <ErrorState error={query.error} title="Не удалось загрузить шаблоны" onRetry={query.reload} />;
  if (!query.data) return <LoadingState label="Загружаем шаблоны…" />;
  const membership = query.data.groups.find((group) => group.groupId === groupId);
  const canManage = !groupId || Boolean(membership?.isAdmin || membership?.role === 'Manager');
  const selectedStyle = query.data.styles.some((style) => style.id === styleId)
    ? styleId
    : (query.data.styles[0]?.id ?? '');
  const styleName = (id: string) => query.data!.styles.find((style) => style.id === id)?.name;

  const resetForm = () => {
    setEditing(null);
    setName('Мой шаблон');
    setSections(initialSections());
    setError(null);
  };
  const load = (template: DocumentTemplate, copy: boolean) => {
    setEditing(copy ? null : template.id);
    setName(template.name + (copy ? ' (копия)' : ''));
    setStyleId(template.styleId);
    setSections(flatten(template.structure.sections));
    setError(null);
  };
  const save = async () => {
    setSaving(true);
    setError(null);
    try {
      const input = { name: name.trim(), styleId: selectedStyle, structure: { schemaVersion: 1, sections } };
      const saved = editing
        ? await templatesApi.update(editing, input)
        : await templatesApi.create(groupId || null, input);
      setEditing(saved.id);
      toast.show(editing ? 'Шаблон сохранён.' : 'Шаблон создан.');
      query.reload();
    } catch (reason) {
      setError(errorMessage(reason));
    } finally {
      setSaving(false);
    }
  };

  return (
    <>
      <PageHeader
        back={returnTo ? { to: returnTo, label: 'К созданию документа' } : { to: '/app', label: 'Мои файлы' }}
        eyebrow="Структура"
        title="Шаблоны документов"
        description="Задайте порядок разделов и уровни заголовков. При создании документа структура будет заполнена автоматически."
        actions={
          <AppButton to={groupId ? `/app/documents/new?group=${groupId}` : '/app/documents/new'}>
            Создать документ
          </AppButton>
        }
      />

      <div className={styles.toolbar}>
        <Field label="Пространство" className={styles.spaceField}>
          {(id) => (
            <Select
              id={id}
              value={groupId}
              onChange={(event) => {
                setGroupId(event.target.value);
                setStyleId('');
                resetForm();
              }}
            >
              <option value="">Личное</option>
              {query.data!.groups.map((group) => (
                <option key={group.groupId} value={group.groupId}>
                  {group.groupName}
                </option>
              ))}
            </Select>
          )}
        </Field>
      </div>

      <div className={styles.layout}>
        <Panel title="Сохранённые шаблоны" className={styles.listPanel}>
          {query.data.templates.length === 0 ? (
            <p className={styles.muted}>Шаблонов пока нет.</p>
          ) : (
            <ul className={styles.templateList}>
              {query.data.templates.map((template) => (
                <li
                  key={template.id}
                  className={template.id === editing ? styles.templateItemActive : styles.templateItem}
                >
                  <span className={styles.templateIcon} aria-hidden="true">
                    <BookmarkIcon size={18} stroke="currentColor" />
                  </span>
                  <span className={styles.templateInfo}>
                    <span className={styles.templateName}>{template.name}</span>
                    <span className={styles.templateMeta}>
                      {template.isSystem && <Badge tone="violet">Системный</Badge>}
                      <span>{countSections(template.structure.sections)} разд.</span>
                      {styleName(template.styleId) && <span>· {styleName(template.styleId)}</span>}
                    </span>
                  </span>
                  {canManage && (
                    <span className={styles.templateActions}>
                      {!template.isSystem && (
                        <AppButton
                          size="sm"
                          variant="ghost"
                          icon={<PenIcon size={15} stroke="currentColor" />}
                          onClick={() => load(template, false)}
                        >
                          Изменить
                        </AppButton>
                      )}
                      <AppButton
                        size="sm"
                        variant="ghost"
                        icon={<CopyIcon size={15} stroke="currentColor" />}
                        onClick={() => load(template, true)}
                      >
                        Копия
                      </AppButton>
                    </span>
                  )}
                </li>
              ))}
            </ul>
          )}
          {!canManage && (
            <p className={styles.muted}>Шаблоны группы настраивают администратор и руководитель.</p>
          )}
        </Panel>

        {canManage && (
          <Panel
            title={editing ? 'Изменение шаблона' : 'Новый шаблон'}
            description={
              <>
                Оформление уровней 5–9 можно предварительно настроить в <Link to="/app/styles">стиле</Link>.
              </>
            }
          >
            <form
              className={styles.form}
              onSubmit={(event) => {
                event.preventDefault();
                void save();
              }}
            >
              <fieldset className={styles.fieldset} disabled={saving}>
                <div className={styles.formRow}>
                  <Field label="Название шаблона">
                    {(id) => (
                      <TextInput
                        id={id}
                        value={name}
                        maxLength={200}
                        onChange={(event) => setName(event.target.value)}
                      />
                    )}
                  </Field>
                  <Field label="Стиль">
                    {(id) => (
                      <Select
                        id={id}
                        value={selectedStyle}
                        onChange={(event) => setStyleId(event.target.value)}
                      >
                        {query.data!.styles.map((style) => (
                          <option key={style.id} value={style.id}>
                            {style.name}
                          </option>
                        ))}
                      </Select>
                    )}
                  </Field>
                </div>

                <div className={styles.sectionsHeader}>
                  <span className={styles.label}>Разделы</span>
                  <span className={styles.muted}>Порядок разделов — порядок в документе</span>
                </div>
                <TemplateSectionsEditor sections={sections} onChange={setSections} />

                {error && (
                  <p className={styles.error} role="alert">
                    {error}
                  </p>
                )}
                <div className={styles.formActions}>
                  <AppButton variant="ghost" onClick={resetForm}>
                    Новый шаблон
                  </AppButton>
                  <AppButton
                    type="submit"
                    variant="primary"
                    loading={saving}
                    disabled={!name.trim() || !sections.length || !selectedStyle}
                  >
                    Сохранить шаблон
                  </AppButton>
                </div>
              </fieldset>
            </form>
          </Panel>
        )}
      </div>
    </>
  );
}
