import { useState, type FormEvent } from 'react';
import { Link, useNavigate } from 'react-router';
import { errorMessage } from '../../api/client';
import { groupsApi } from '../../api/groups';
import { invitationsApi } from '../../api/invitations';
import { GROUP_NAME_MAX_LENGTH } from '../../api/types';
import { useCurrentUser } from '../../auth/currentUserContext';
import { AppButton } from '../../components/app/AppButton';
import { Avatar } from '../../components/app/Avatar';
import { Badge } from '../../components/app/Badge';
import { Field, TextInput } from '../../components/app/Field';
import { PageHeader } from '../../components/app/PageHeader';
import { Panel } from '../../components/app/Panel';
import { useToast } from '../../components/app/toastContext';
import { CalendarIcon, SettingsIcon, TrashIcon } from '../../components/icons';
import { InviteForm } from './InviteForm';
import styles from './CreateGroupPage.module.css';

/** Приглашение, которое отправится сразу после создания группы. */
interface PendingInvite {
  email: string;
  lifetime: number | null;
}

function validateName(name: string) {
  const trimmed = name.trim();
  if (!trimmed) return 'Введите название группы.';
  if (trimmed.length > GROUP_NAME_MAX_LENGTH) return `Не длиннее ${GROUP_NAME_MAX_LENGTH} символов.`;
  return null;
}

export function CreateGroupPage() {
  const { user } = useCurrentUser();
  const navigate = useNavigate();
  const toast = useToast();

  const [name, setName] = useState('');
  const [nameTouched, setNameTouched] = useState(false);
  const [invites, setInvites] = useState<PendingInvite[]>([]);
  const [submitting, setSubmitting] = useState(false);
  const [submitError, setSubmitError] = useState<string | null>(null);

  const nameError = nameTouched ? validateName(name) : null;

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault();
    setNameTouched(true);
    if (validateName(name)) return;

    setSubmitting(true);
    setSubmitError(null);
    try {
      const group = await groupsApi.create(name.trim());

      // Последовательно: gateway ограничивает частоту запросов.
      const failed: string[] = [];
      for (const invite of invites) {
        try {
          await invitationsApi.send(group.id, invite.email, invite.lifetime);
        } catch (reason) {
          failed.push(`${invite.email}: ${errorMessage(reason)}`);
        }
      }

      if (failed.length) {
        toast.show(`Группа создана, но не все приглашения отправлены. ${failed.join(' ')}`, 'error');
      } else {
        toast.show(`Группа «${group.name}» создана.`);
      }
      navigate(`/app/groups/${group.id}`, { replace: true });
    } catch (reason) {
      setSubmitError(errorMessage(reason));
      setSubmitting(false);
    }
  };

  return (
    <form onSubmit={(event) => void handleSubmit(event)} noValidate>
      <PageHeader
        back={{ to: '/app/groups', label: 'Все группы' }}
        eyebrow="Новая группа"
        title="Создать группу"
        description="Вы станете администратором группы. Участников можно пригласить сейчас или позже."
      />

      <div className={styles.layout}>
        <div className={styles.column}>
          <Panel title="Основное">
            <Field
              label="Название группы"
              hint="Например, номер учебной группы или название курса."
              error={nameError}
              counter={{ value: name.trim().length, max: GROUP_NAME_MAX_LENGTH }}
            >
              {(id, describedBy) => (
                <TextInput
                  id={id}
                  aria-describedby={describedBy}
                  value={name}
                  onChange={(event) => setName(event.target.value)}
                  onBlur={() => setNameTouched(true)}
                  invalid={Boolean(nameError)}
                  placeholder="ЭФБО-01-24"
                  autoFocus
                />
              )}
            </Field>
          </Panel>

          <Panel
            title={
              <span className={styles.soonTitle}>
                Описание, дедлайны и стили <Badge tone="neutral">Скоро</Badge>
              </span>
            }
            description="Бэкенд пока хранит у группы только название. Эти настройки появятся вместе с соответствующим API."
          >
            <ul className={styles.soonList}>
              <li>
                <CalendarIcon size={18} />
                Основной и промежуточные дедлайны с описанием этапов
              </li>
              <li>
                <SettingsIcon size={18} />
                Стили оформления, закреплённые за группой. <Link to="/app/styles">Посмотреть стили</Link>
              </li>
            </ul>
          </Panel>
        </div>

        <div className={styles.column}>
          <Panel
            title="Участники"
            description="Приглашения отправятся после создания группы. Участник вступит, когда примет приглашение."
          >
            <InviteForm
              actionLabel="Добавить"
              onInvite={(email, lifetime) => {
                const normalized = email.toLowerCase();
                if (normalized === user.email?.trim().toLowerCase()) {
                  throw new Error('Себя приглашать не нужно — вы станете администратором.');
                }
                if (invites.some((invite) => invite.email.toLowerCase() === normalized)) {
                  throw new Error('Этот email уже в списке.');
                }
                setInvites((list) => [...list, { email, lifetime }]);
              }}
            />

            <ul className={styles.members}>
              <li className={styles.member}>
                <Avatar name={user.displayName} avatarUrl={user.avatarUrl} size={36} />
                <span className={styles.memberName}>{user.displayName}</span>
                <Badge tone="gradient">Администратор</Badge>
              </li>
              {invites.map((invite) => (
                <li key={invite.email} className={styles.member}>
                  <Avatar name={invite.email} size={36} />
                  <span className={styles.memberName}>{invite.email}</span>
                  <Badge>Приглашение</Badge>
                  <button
                    type="button"
                    className={styles.remove}
                    onClick={() => setInvites((list) => list.filter((item) => item.email !== invite.email))}
                    aria-label={`Убрать ${invite.email}`}
                  >
                    <TrashIcon size={16} stroke="currentColor" />
                  </button>
                </li>
              ))}
            </ul>
          </Panel>

          {submitError && (
            <p className={styles.error} role="alert">
              {submitError}
            </p>
          )}
          <AppButton type="submit" variant="primary" loading={submitting} className={styles.submit}>
            Создать группу
          </AppButton>
        </div>
      </div>
    </form>
  );
}
