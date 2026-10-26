// Показывает создание документа и загрузку личного DOCX.
import { useState, type FormEvent } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router';
import { errorMessage } from '../../api/client';
import { DOCUMENT_TITLE_MAX_LENGTH, documentsApi, stylesApi } from '../../api/documents';
import { templatesApi } from '../../api/documentTemplates';
import { usersApi } from '../../api/users';
import { useApiQuery } from '../../api/useApiQuery';
import { useCurrentUser } from '../../auth/currentUserContext';
import { AppButton } from '../../components/app/AppButton';
import { Badge } from '../../components/app/Badge';
import { Field, Select, TextInput } from '../../components/app/Field';
import { PageHeader } from '../../components/app/PageHeader';
import { Panel } from '../../components/app/Panel';
import { useToast } from '../../components/app/toastContext';
import { PenIcon, PlusIcon } from '../../components/icons';
import styles from './CreateDocumentPage.module.css';
import { ImportDocumentPanel } from './ImportDocumentPanel';

const TITLE_MAX_LENGTH = DOCUMENT_TITLE_MAX_LENGTH;
const PERSONAL = 'personal';

export function CreateDocumentPage() {
  const { user } = useCurrentUser();
  const navigate = useNavigate();
  const toast = useToast();
  const [searchParams] = useSearchParams();

  const groups = useApiQuery((signal) => usersApi.getGroups(user.id, signal), [user.id], { sync: ['Group'] });

  const [title, setTitle] = useState('');
  const [touched, setTouched] = useState(false);
  const [space, setSpace] = useState(searchParams.get('group') ?? PERSONAL);
  const styleList = useApiQuery(
    (signal) => (space === PERSONAL ? stylesApi.list(signal) : stylesApi.listForGroup(space, signal)),
    [space],
  );
  // Без явного выбора используем стиль шаблона или системный профиль.
  const templates = useApiQuery(
    (signal) => templatesApi.list(space === PERSONAL ? null : space, signal),
    [space],
  );
  const [templateId, setTemplateId] = useState('');
  const selectedTemplate = templates.data?.find(
    (template) =>
      template.id === templateId &&
      (space === PERSONAL ? template.groupId === null : template.groupId === space),
  );
  const [styleId, setStyleId] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [submitError, setSubmitError] = useState<string | null>(null);

  const trimmed = title.trim();
  const titleError = !trimmed
    ? 'Введите название работы.'
    : trimmed.length > TITLE_MAX_LENGTH
      ? `Не длиннее ${TITLE_MAX_LENGTH} символов.`
      : null;
  const selectedGroup = groups.data?.find((group) => group.groupId === space);
  // Групповой документ использует системный профиль или независимый стиль этой группы.
  const availableStyles = (styleList.data ?? []).filter(
    (style) =>
      style.isSystem ||
      (space === PERSONAL ? style.groupId === null : style.groupId === selectedGroup?.groupId),
  );
  const defaultStyleId = availableStyles.find((style) => style.isSystem)?.id ?? null;
  const effectiveStyleId = availableStyles.some((style) => style.id === styleId)
    ? styleId
    : (selectedTemplate?.styleId ?? defaultStyleId);

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault();
    setTouched(true);
    if (titleError) return;

    setSubmitting(true);
    setSubmitError(null);
    try {
      const document = selectedGroup
        ? await documentsApi.createForGroup(
            selectedGroup.groupId,
            trimmed,
            effectiveStyleId,
            selectedTemplate?.id ?? null,
          )
        : await documentsApi.create(trimmed, effectiveStyleId, selectedTemplate?.id ?? null);
      toast.show(`Файл «${document.title}» создан.`);
      navigate(`/app/documents/${document.id}`);
    } catch (reason) {
      setSubmitError(errorMessage(reason));
      setSubmitting(false);
    }
  };

  return (
    <form onSubmit={(event) => void handleSubmit(event)} noValidate>
      <PageHeader
        back={{ to: '/app', label: 'Мои файлы' }}
        eyebrow="Новая работа"
        title="Создание документа"
        description="Документ сохраняется на сервере в формате DOCX. Выберите сохранённую структуру или начните с пустой работы."
      />

      {space === PERSONAL && <ImportDocumentPanel />}
      <div className={styles.layout}>
        <Panel title="Документ">
          <Field
            label="Название"
            error={touched ? titleError : null}
            counter={{ value: trimmed.length, max: TITLE_MAX_LENGTH }}
          >
            {(id, describedBy) => (
              <TextInput
                id={id}
                aria-describedby={describedBy}
                value={title}
                onChange={(event) => setTitle(event.target.value)}
                onBlur={() => setTouched(true)}
                invalid={touched && Boolean(titleError)}
                placeholder="Например, «Беспилотные системы»"
                autoFocus
              />
            )}
          </Field>

          <Field
            label="Где хранить"
            hint={
              selectedGroup
                ? 'Работа будет принадлежать группе и останется в ней, даже если вы выйдете из группы: доступ к ней вы потеряете. Скачать копию можно, пока доступ есть.'
                : 'Личный документ видите только вы и те, кому вы выдадите доступ.'
            }
          >
            {(id, describedBy) => (
              <Select
                id={id}
                aria-describedby={describedBy}
                value={space}
                onChange={(event) => {
                  setSpace(event.target.value);
                  setStyleId(null);
                  setTemplateId('');
                }}
              >
                <option value={PERSONAL}>Личное пространство</option>
                {(groups.data ?? []).map((group) => (
                  <option key={group.groupId} value={group.groupId}>
                    Группа «{group.groupName}»
                  </option>
                ))}
              </Select>
            )}
          </Field>
        </Panel>

        <Panel
          title="Шаблон структуры"
          actions={
            <AppButton to="/app/templates" size="sm">
              Настроить шаблоны
            </AppButton>
          }
        >
          {templates.error != null && <p role="alert">{errorMessage(templates.error)}</p>}
          <Field label="Начальная структура">
            {(id) => (
              <Select
                id={id}
                value={selectedTemplate?.id ?? ''}
                onChange={(event) => setTemplateId(event.target.value)}
              >
                <option value="">Без шаблона</option>
                {templates.data
                  ?.filter((template) =>
                    space === PERSONAL ? template.groupId === null : template.groupId === space,
                  )
                  .map((template) => (
                    <option key={template.id} value={template.id}>
                      {template.name}
                    </option>
                  ))}
              </Select>
            )}
          </Field>
          {selectedTemplate && (
            <>
              <p>Шаблон задаёт структуру. Стиль оформления можно выбрать ниже.</p>
              <ol>
                {selectedTemplate.structure.sections
                  .filter((section) => section.kind !== 'TitlePage')
                  .map((section) => (
                    <li key={section.key}>{section.title}</li>
                  ))}
              </ol>
            </>
          )}
        </Panel>
        <Panel
          title="Стиль оформления"
          description="Поля страницы, шрифты и отступы применяются к DOCX на сервере при каждом сохранении."
          actions={
            <AppButton
              to="/app/styles"
              size="sm"
              variant="ghost"
              icon={<PlusIcon size={15} stroke="currentColor" />}
            >
              Добавить свой
            </AppButton>
          }
        >
          {styleList.error ? <p className={styles.styleError}>{errorMessage(styleList.error)}</p> : null}
          <div className={styles.styles} role="radiogroup" aria-label="Стиль оформления">
            {availableStyles.map((style) => {
              const checked = effectiveStyleId === style.id;
              return (
                <label key={style.id} className={checked ? styles.styleActive : styles.style}>
                  <input
                    type="radio"
                    name="style"
                    value={style.id}
                    checked={checked}
                    onChange={() => setStyleId(style.id)}
                    className={styles.radio}
                  />
                  <span className={styles.radioMark} aria-hidden="true" />
                  <span className={styles.styleName}>{style.name}</span>
                  {style.isSystem && <Badge tone="violet">Системный</Badge>}
                  {style.groupId && <Badge tone="blue">Группа</Badge>}
                  <Link
                    to={`/app/styles/${style.id}`}
                    className={styles.editStyle}
                    aria-label={`Открыть стиль «${style.name}»`}
                    title="Открыть в редакторе стиля"
                  >
                    <PenIcon size={16} stroke="currentColor" />
                  </Link>
                </label>
              );
            })}
          </div>
        </Panel>
      </div>

      <div className={styles.footer}>
        {submitError && (
          <p className={styles.submitError} role="alert">
            {submitError}
          </p>
        )}
        <AppButton to="/app" variant="ghost">
          Отмена
        </AppButton>
        <AppButton type="submit" variant="primary" loading={submitting}>
          Создать документ
        </AppButton>
      </div>
    </form>
  );
}
