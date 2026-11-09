import { useEffect, useState } from 'react';
import { useBlocker, useLocation, useNavigate, useParams, useSearchParams } from 'react-router';
import { ApiError, errorMessage } from '../../api/client';
import { stylesApi, type DocumentStyle, type DocumentStyleDefinition, type StyleObject } from '../../api/documents';
import { usersApi } from '../../api/users';
import { useApiQuery } from '../../api/useApiQuery';
import { useCurrentUser } from '../../auth/currentUserContext';
import { AppButton } from '../../components/app/AppButton';
import { ConfirmDialog } from '../../components/app/ConfirmDialog';
import { Field, Select, TextInput } from '../../components/app/Field';
import { PageHeader } from '../../components/app/PageHeader';
import { EmptyState, ErrorState, LoadingState } from '../../components/app/StateViews';
import { useToast } from '../../components/app/toastContext';
import { StyleFields, styleLabel } from './StyleFields';
import { StylePreview } from './StylePreview';
import styles from './StyleEditorPage.module.css';

export function StyleEditorPage() {
  const { styleId = '' } = useParams();
  const { user } = useCurrentUser();
  const [search] = useSearchParams();
  const groupId = search.get('group');
  const query = useApiQuery(async (signal) => {
    const memberships = await usersApi.getGroups(user.id, signal);
    const available = groupId ? await stylesApi.listForGroup(groupId, signal) : await stylesApi.list(signal);
    const found = available.find((item) => item.id === styleId);
    return { style: found ?? null, memberships };
  }, [styleId, user.id, groupId]);
  if (query.error) return <ErrorState error={query.error} title="Не удалось загрузить стиль" onRetry={query.reload} />;
  if (!query.data) return <LoadingState label="Загружаем стиль…" />;
  const { style, memberships } = query.data;
  if (!style) return <EmptyState title="Стиль не найден" description="Стиль удалён или недоступен вам." action={<AppButton to="/app/styles">К списку стилей</AppButton>} />;
  const membership = memberships.find((item) => item.groupId === style.groupId);
  const canEdit = !style.isSystem && (style.groupId
    ? Boolean(membership && (membership.isAdmin || membership.role === 'Manager')) : style.createdByUserId === user.id);
  return <StyleEditor key={style.id} stored={style} canEdit={canEdit} onSaved={(saved) => query.setData({ memberships, style: saved })} />;
}

/** Группы элементов оформления по назначению — для навигации редактора стиля. */
const ELEMENT_GROUPS: { label: string; match: (key: string) => boolean }[] = [
  { label: 'Страница', match: (key) => key === 'layout' || key === 'TitlePage' },
  { label: 'Текст', match: (key) => ['Body', 'Note', 'inlineStyles'].includes(key) },
  { label: 'Заголовки', match: (key) => key === 'StructuralHeading' || /^Heading\d$/.test(key) },
  { label: 'Списки', match: (key) => /List$/.test(key) || key === 'BibliographyItem' },
  { label: 'Содержание', match: (key) => key.startsWith('TocEntry') },
  { label: 'Рисунки и таблицы', match: (key) => key.startsWith('Figure') || key.startsWith('Table') },
  { label: 'Формулы и сноски', match: (key) => key.startsWith('Formula') || key === 'Footnote' },
  { label: 'Приложения', match: (key) => key.startsWith('Appendix') },
  { label: 'Документ', match: () => true },
];

function groupTabs<T extends { key: string }>(tabs: T[]) {
  const rest = [...tabs];
  return ELEMENT_GROUPS.map((group) => ({
    label: group.label,
    tabs: rest.filter((tab) => group.match(tab.key)).map((tab) => rest.splice(rest.indexOf(tab), 1)[0]),
  })).filter((group) => group.tabs.length > 0);
}

/** Стиль открыт из редактора документа: «назад» ведёт в этот документ, а не к списку стилей. */
function returnPath(state: unknown) {
  const value = (state as { returnTo?: unknown } | null)?.returnTo;
  return typeof value === 'string' && /^\/app\/documents\/[\w-]+$/.test(value) ? value : null;
}

function StyleEditor({ stored, canEdit, onSaved }: { stored: DocumentStyle; canEdit: boolean; onSaved: (style: DocumentStyle) => void }) {
  const navigate = useNavigate();
  const location = useLocation();
  const returnTo = returnPath(location.state);
  const toast = useToast();
  const [name, setName] = useState(stored.name);
  const [definition, setDefinition] = useState<DocumentStyleDefinition>(() => {
    const result = structuredClone(stored.definition);
    result.layout.pageNumbering.firstNumberedPage ??= 1;
    return result;
  });
  const [section, setSection] = useState('layout');
  const [saving, setSaving] = useState(false);
  const [confirmDelete, setConfirmDelete] = useState(false);
  const [deleted, setDeleted] = useState(false);
  const [forbidden, setForbidden] = useState(false);
  const [formError, setFormError] = useState<string | null>(null);
  const readOnly = !canEdit || forbidden || deleted;
  const dirty = !readOnly && (name !== stored.name || JSON.stringify(definition) !== JSON.stringify(stored.definition));
  const blocker = useBlocker(({ currentLocation, nextLocation }) => dirty && currentLocation.pathname !== nextLocation.pathname);
  useEffect(() => { if (deleted) navigate('/app/styles'); }, [deleted, navigate]);
  const tabs = [
    { key: 'layout', label: 'Страница и колонтитулы' },
    ...definition.blockStyles.styles.map((block) => ({ key: block.kind, label: styleLabel(block.kind) })),
    { key: 'inlineStyles', label: 'Гиперссылки' },
    { key: 'rules', label: 'Правила документа' },
    { key: 'sectionOverrides', label: 'Переопределения разделов' },
  ];
  const selectedBlock = definition.blockStyles.styles.find((block) => block.kind === section);
  const value = selectedBlock
    ? Object.fromEntries(Object.entries(selectedBlock).filter(([key, item]) => key !== 'kind' && item !== null)) as unknown as StyleObject
    : (definition as unknown as StyleObject)[section];
  const change = (next: unknown) => {
    setFormError(null);
    if (selectedBlock) setDefinition((previous) => ({ ...previous, blockStyles: { styles: previous.blockStyles.styles.map((block) => block.kind === section
      ? { ...block, ...next as object } : block) } }));
    else setDefinition((previous) => ({ ...previous, [section]: next }));
  };
  const persist = async (duplicate: boolean) => {
    if (!name.trim()) { setFormError('Введите название стиля.'); return; }
    setSaving(true);
    try {
      const saved = duplicate ? await stylesApi.create(`${name.trim()} (копия)`, definition)
        : await stylesApi.update(stored.id, name.trim(), definition);
      if (duplicate) navigate(`/app/styles/${saved.id}`, { state: location.state });
      else { onSaved(saved); setName(saved.name); setDefinition(structuredClone(saved.definition)); }
      toast.show(duplicate ? 'Создана личная копия.' : 'Стиль сохранён.');
    } catch (reason) {
      if (reason instanceof ApiError && reason.status === 403) setForbidden(true);
      setFormError(errorMessage(reason));
    } finally { setSaving(false); }
  };
  return <>
    <PageHeader back={returnTo ? { to: returnTo, label: 'К документу' } : { to: '/app/styles', label: 'Все стили' }} eyebrow="Редактор стиля" title={name || 'Без названия'} actions={<>
      <AppButton loading={saving} onClick={() => void persist(true)}>Дублировать</AppButton>
      {!readOnly && <AppButton variant="primary" loading={saving} disabled={!dirty || !name.trim()} onClick={() => void persist(false)}>Сохранить стиль</AppButton>}
      {!readOnly && <AppButton variant="danger" onClick={() => setConfirmDelete(true)}>Удалить стиль</AppButton>}
    </>} />
    {confirmDelete && <ConfirmDialog title="Удалить стиль?" description="Удаление возможно, если этот стиль не используется документами и шаблонами."
      confirmLabel="Удалить стиль" tone="danger" onClose={() => setConfirmDelete(false)} onConfirm={async () => {
        await stylesApi.remove(stored.id); setConfirmDelete(false); setDeleted(true); toast.show('Стиль удалён.');
      }} />}
    {readOnly && <p className={styles.readonly}>{stored.isSystem ? 'Системный профиль защищён. Создайте копию для своих настроек.' : 'Изменение недоступно. Можно создать личную копию.'}</p>}
    {formError && <p className={styles.readonly} role="alert">{formError}</p>}
    <div className={styles.editor}>
      <aside className={styles.elements}><span className={styles.asideTitle}>Настройки оформления</span>
        {groupTabs(tabs).map((group) => <div key={group.label} className={styles.elementGroup}>
          <span className={styles.elementGroupLabel}>{group.label}</span>
          <ul>{group.tabs.map((tab) => <li key={tab.key}><button type="button" className={section === tab.key ? styles.elementActive : styles.element}
            aria-current={section === tab.key || undefined} onClick={() => setSection(tab.key)}>{tab.label}</button></li>)}</ul>
        </div>)}
        {!readOnly && <Field label="Добавить уровень заголовка" className={styles.addLevel}>{(id) =>
          <Select id={id} value="" onChange={(event) => {
            if (!event.target.value) return;
            const kind = event.target.value;
            const level = Number(kind.slice(7));
            setDefinition((previous) => ({ ...previous, blockStyles: { styles: [...previous.blockStyles.styles,
              { kind, paragraph: structuredClone(previous.blockStyles.styles.find((item) => item.kind === 'Heading4')!.paragraph) }] },
              rules: { ...previous.rules, headingNumbering: { ...previous.rules.headingNumbering as StyleObject, maximumDepth: Math.max(level, Number((previous.rules.headingNumbering as StyleObject).maximumDepth)) } } }));
            setSection(kind);
          }}><option value="">Выберите уровень</option>{[5, 6, 7, 8, 9].filter((level) => !definition.blockStyles.styles.some((item) => item.kind === `Heading${level}`))
            .map((level) => <option key={level} value={`Heading${level}`}>Заголовок {level}</option>)}</Select>}
        </Field>}
      </aside>
      <section className={styles.properties}>
        <Field label="Название стиля">{(id) => <TextInput id={id} value={name} maxLength={200} disabled={readOnly} onChange={(event) => setName(event.target.value)} />}</Field>
        <h2 className={styles.sectionTitle}>{tabs.find((tab) => tab.key === section)?.label}</h2>
        <fieldset className={styles.fields} disabled={readOnly || saving}>
          <StyleFields value={value} path={section} onChange={change} definition={definition} />
        </fieldset>
      </section>
      <section className={styles.previewSection} aria-label="Предпросмотр стиля">
        <span className={styles.asideTitle}>Предпросмотр</span>
        <StylePreview stored={stored} definition={definition} section={section} />
        <p className={styles.pendingHint}>Обновляется сразу при изменении настроек. Экранный образец приблизителен: пагинация и разметка полей проверяются в скачанном DOCX. Изменение стиля применяется при сохранении текста или повторном назначении стиля документу.</p>
      </section>
    </div>
    {blocker.state === 'blocked' && <ConfirmDialog title="Уйти без сохранения?" description="Изменения стиля будут потеряны." confirmLabel="Уйти" tone="danger" onClose={() => blocker.reset()} onConfirm={async () => blocker.proceed()} />}
  </>;
}
