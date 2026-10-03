import { useState, type FormEvent } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router';
import { usersApi } from '../../api/users';
import { useApiQuery } from '../../api/useApiQuery';
import { useCurrentUser } from '../../auth/currentUserContext';
import { AppButton } from '../../components/app/AppButton';
import { Badge } from '../../components/app/Badge';
import { DemoNotice } from '../../components/app/DemoNotice';
import { Field, Select, TextInput } from '../../components/app/Field';
import { PageHeader } from '../../components/app/PageHeader';
import { Panel } from '../../components/app/Panel';
import { useToast } from '../../components/app/toastContext';
import { PenIcon, PlusIcon } from '../../components/icons';
import { demoDocuments, demoStyles } from '../../demo/demoStore';
import { SYSTEM_STYLE_ID } from '../../demo/styleDefaults';
import { useDemoData } from '../../demo/useDemoData';
import styles from './CreateDocumentPage.module.css';

const TITLE_MAX_LENGTH = 200;
const PERSONAL = 'personal';

export function CreateDocumentPage() {
  const { user } = useCurrentUser();
  const navigate = useNavigate();
  const toast = useToast();
  const [searchParams] = useSearchParams();
  useDemoData();

  const groups = useApiQuery((signal) => usersApi.getGroups(user.id, signal), [user.id]);

  const [title, setTitle] = useState('');
  const [touched, setTouched] = useState(false);
  const [space, setSpace] = useState(searchParams.get('group') ?? PERSONAL);
  const [styleId, setStyleId] = useState(SYSTEM_STYLE_ID);

  const trimmed = title.trim();
  const titleError = !trimmed
    ? 'Введите название работы.'
    : trimmed.length > TITLE_MAX_LENGTH
      ? `Не длиннее ${TITLE_MAX_LENGTH} символов.`
      : null;
  const selectedGroup = groups.data?.find((group) => group.groupId === space);

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault();
    setTouched(true);
    if (titleError) return;

    const document = demoDocuments.create({
      title: trimmed,
      styleId,
      groupId: selectedGroup?.groupId ?? null,
      groupName: selectedGroup?.groupName ?? null,
    });
    toast.show(`Файл «${document.title}» создан.`);
    navigate(`/app/documents/${document.id}`);
  };

  return (
    <form onSubmit={handleSubmit} noValidate>
      <PageHeader
        back={{ to: '/app', label: 'Мои файлы' }}
        eyebrow="Новая работа"
        title="Создание документа"
        description="Документ создаётся со структурой по шаблону: введение, основная часть, заключение и список источников."
      />
      <DemoNotice>
        API документов в бэкенде пока нет: файл будет демонстрационным и сохранится только в этом браузере.
      </DemoNotice>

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
                ? 'Документ будет принадлежать группе и останется в ней, даже если вы выйдете из группы.'
                : 'Личный документ видите только вы и те, кому вы выдадите доступ.'
            }
          >
            {(id, describedBy) => (
              <Select
                id={id}
                aria-describedby={describedBy}
                value={space}
                onChange={(event) => setSpace(event.target.value)}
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
          title="Стиль оформления"
          description="Поля, шрифты, нумерация и подписи применяются автоматически."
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
          <div className={styles.styles} role="radiogroup" aria-label="Стиль оформления">
            {demoStyles.list().map((style) => (
              <label key={style.id} className={styleId === style.id ? styles.styleActive : styles.style}>
                <input
                  type="radio"
                  name="style"
                  value={style.id}
                  checked={styleId === style.id}
                  onChange={() => setStyleId(style.id)}
                  className={styles.radio}
                />
                <span className={styles.radioMark} aria-hidden="true" />
                <span className={styles.styleName}>{style.name}</span>
                {style.isSystem && <Badge tone="violet">Системный</Badge>}
                <Link
                  to={`/app/styles/${style.id}`}
                  className={styles.editStyle}
                  aria-label={`Открыть стиль «${style.name}»`}
                  title="Открыть в редакторе стиля"
                >
                  <PenIcon size={16} stroke="currentColor" />
                </Link>
              </label>
            ))}
          </div>
        </Panel>
      </div>

      <div className={styles.footer}>
        <AppButton to="/app" variant="ghost">
          Отмена
        </AppButton>
        <AppButton type="submit" variant="primary">
          Создать документ
        </AppButton>
      </div>
    </form>
  );
}
