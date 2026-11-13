import { useState, type FormEvent } from 'react';
import { Link, useLocation, useNavigate, useSearchParams } from 'react-router';
import { errorMessage } from '../../api/client';
import { DOCUMENT_TITLE_MAX_LENGTH, documentsApi, stylesApi } from '../../api/documents';
import { templatesApi } from '../../api/documentTemplates';
import { usersApi } from '../../api/users';
import { useApiQuery } from '../../api/useApiQuery';
import { useCurrentUser } from '../../auth/currentUserContext';
import { AppButton } from '../../components/app/AppButton';
import { Badge } from '../../components/app/Badge';
import { Field, TextInput } from '../../components/app/Field';
import { PageHeader } from '../../components/app/PageHeader';
import { Panel } from '../../components/app/Panel';
import { EmptyState, ErrorState, LoadingState } from '../../components/app/StateViews';
import { useToast } from '../../components/app/toastContext';
import { PenIcon, PlusIcon } from '../../components/icons';
import { StylePreview } from '../styles/StylePreview';
import { TemplatePicker } from './TemplatePicker';
import styles from './CreateDocumentPage.module.css';

interface DocumentGroup {
  groupId: string;
  groupName: string;
}

/**
 * `/app/documents/new`: пространство задаётся местом, откуда начато создание. `?group=<id>` — документ
 * группы (кнопка в группе), без параметра — личный. Документ не переносится между пространствами.
 */
export function CreateDocumentPage() {
  const [searchParams] = useSearchParams();
  const groupId = searchParams.get('group');
  return groupId ? (
    <GroupDocumentForm key={groupId} groupId={groupId} />
  ) : (
    <CreateDocumentForm group={null} />
  );
}

/** Без подтверждённого членства форма не показывается: иначе документ мог бы уйти не в то пространство. */
function GroupDocumentForm({ groupId }: { groupId: string }) {
  const { user } = useCurrentUser();
  const memberships = useApiQuery((signal) => usersApi.getGroups(user.id, signal), [user.id], {
    sync: ['Group'],
  });

  if (memberships.error) {
    return (
      <ErrorState error={memberships.error} title="Не удалось открыть группу" onRetry={memberships.reload} />
    );
  }
  if (!memberships.data) return <LoadingState label="Загружаем группу…" />;
  const group = memberships.data.find((item) => item.groupId === groupId);
  if (!group) {
    return (
      <EmptyState
        title="Группа недоступна"
        description="Вы не состоите в этой группе или она удалена, поэтому создать в ней документ нельзя."
        action={<AppButton to="/app/groups">К группам</AppButton>}
      />
    );
  }
  return <CreateDocumentForm group={group} />;
}

function CreateDocumentForm({ group }: { group: DocumentGroup | null }) {
  const navigate = useNavigate();
  const location = useLocation();
  const toast = useToast();
  const groupId = group?.groupId ?? null;
  const back = group ? `/app/groups/${group.groupId}` : '/app';

  const [title, setTitle] = useState('');
  // Ошибка названия показывается после попытки создать документ. При проверке на blur она появлялась бы
  // при нажатии на карточку ниже и сдвигала карточки под курсором, так что клик не попадал бы в цель.
  const [submitted, setSubmitted] = useState(false);
  const styleList = useApiQuery(
    (signal) => (groupId ? stylesApi.listForGroup(groupId, signal) : stylesApi.list(signal)),
    [groupId],
  );
  const templates = useApiQuery((signal) => templatesApi.list(groupId, signal), [groupId]);
  const [templateId, setTemplateId] = useState('');
  const [styleId, setStyleId] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [submitError, setSubmitError] = useState<string | null>(null);

  const trimmed = title.trim();
  const titleError = trimmed ? null : 'Введите название работы.';
  // Групповому документу сервер разрешает только шаблоны этой группы; личному — системные и свои.
  const availableTemplates = (templates.data ?? []).filter((template) => template.groupId === groupId);
  const selectedTemplate = availableTemplates.find((template) => template.id === templateId);
  // Групповой документ использует системный профиль или независимый стиль этой группы.
  const availableStyles = (styleList.data ?? []).filter(
    (style) => style.isSystem || style.groupId === groupId,
  );
  // Без явного выбора используем стиль шаблона или системный профиль.
  const effectiveStyleId = availableStyles.some((style) => style.id === styleId)
    ? styleId
    : (selectedTemplate?.styleId ?? availableStyles.find((style) => style.isSystem)?.id ?? null);
  const previewStyle = styleList.data?.find((style) => style.id === effectiveStyleId);

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault();
    setSubmitted(true);
    if (titleError) return;

    setSubmitting(true);
    setSubmitError(null);
    try {
      const document = groupId
        ? await documentsApi.createForGroup(groupId, trimmed, effectiveStyleId, selectedTemplate?.id ?? null)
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
        back={group ? { to: back, label: 'К группе' } : { to: back, label: 'Мои файлы' }}
        eyebrow={group ? `Группа «${group.groupName}»` : 'Личное пространство'}
        title="Создание документа"
        description={
          group
            ? 'Работа будет принадлежать группе и останется в ней, даже если вы выйдете из группы: доступ к ней вы потеряете. Скачать копию можно, пока доступ есть.'
            : 'Личный документ видите только вы и те, кому вы выдадите доступ.'
        }
      />

      <div className={styles.stack}>
        <Panel>
          <Field
            label="Название"
            className={styles.titleField}
            error={submitted ? titleError : null}
            counter={{ value: title.length, max: DOCUMENT_TITLE_MAX_LENGTH }}
          >
            {(id, describedBy) => (
              <TextInput
                id={id}
                aria-describedby={describedBy}
                value={title}
                maxLength={DOCUMENT_TITLE_MAX_LENGTH}
                onChange={(event) => setTitle(event.target.value)}
                invalid={submitted && Boolean(titleError)}
                placeholder="Например, «Беспилотные системы»"
                autoFocus
              />
            )}
          </Field>
        </Panel>

        <Panel
          title="Структура документа"
          actions={
            <AppButton to="/app/templates" size="sm" state={{ returnTo: `${location.pathname}${location.search}` }}>
              Настроить шаблоны
            </AppButton>
          }
        >
          {templates.error != null && (
            <p className={styles.styleError} role="alert">
              {errorMessage(templates.error)}
            </p>
          )}
          <TemplatePicker
            templates={availableTemplates}
            styleList={styleList.data ?? []}
            selectedId={selectedTemplate?.id ?? ''}
            onSelect={setTemplateId}
          />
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
          <div className={styles.stylePicker}>
            <div className={styles.styleList}>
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
                        to={`/app/styles/${style.id}${groupId ? `?group=${groupId}` : ''}`}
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
            </div>
            {previewStyle && (
              <figure className={styles.stylePreview}>
                <figcaption className={styles.previewCaption}>
                  Образец документа в стиле «{previewStyle.name}»
                </figcaption>
                <StylePreview stored={previewStyle} definition={previewStyle.definition} section="" />
              </figure>
            )}
          </div>
        </Panel>
      </div>

      <div className={styles.footer}>
        {submitError && (
          <p className={styles.submitError} role="alert">
            {submitError}
          </p>
        )}
        <AppButton to={back} variant="ghost">
          Отмена
        </AppButton>
        <AppButton type="submit" variant="primary" loading={submitting}>
          Создать документ
        </AppButton>
      </div>
    </form>
  );
}
