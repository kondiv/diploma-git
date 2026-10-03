import { useState, type FormEvent } from 'react';
import { Link, useNavigate } from 'react-router';
import { errorMessage } from '../../api/client';
import { groupsApi } from '../../api/groups';
import { GROUP_MAX_MEMBERS, GROUP_NAME_MAX_LENGTH, type PublicUser } from '../../api/types';
import { useCurrentUser } from '../../auth/currentUserContext';
import { AppButton } from '../../components/app/AppButton';
import { Avatar } from '../../components/app/Avatar';
import { Badge } from '../../components/app/Badge';
import { Field, TextInput } from '../../components/app/Field';
import { PageHeader } from '../../components/app/PageHeader';
import { Panel } from '../../components/app/Panel';
import { useToast } from '../../components/app/toastContext';
import { CalendarIcon, LinkIcon, SettingsIcon, TrashIcon } from '../../components/icons';
import { MemberLookup } from './MemberLookup';
import styles from './CreateGroupPage.module.css';

// Создатель занимает одно из мест группы.
const MAX_INVITES = GROUP_MAX_MEMBERS - 1;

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
  const [members, setMembers] = useState<PublicUser[]>([]);
  const [submitting, setSubmitting] = useState(false);
  const [submitError, setSubmitError] = useState<string | null>(null);

  const nameError = nameTouched ? validateName(name) : null;
  const limitReached = members.length >= MAX_INVITES;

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
      for (const member of members) {
        try {
          await groupsApi.addMember(group.id, member.id);
        } catch (reason) {
          failed.push(`${member.displayName}: ${errorMessage(reason)}`);
        }
      }

      if (failed.length) {
        toast.show(`Группа создана, но добавить удалось не всех. ${failed.join(' ')}`, 'error');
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
        description="Вы станете администратором группы. Участников можно добавить сейчас или позже."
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
              <li>
                <LinkIcon size={18} />
                Приглашения по ссылке и по email
              </li>
            </ul>
          </Panel>
        </div>

        <div className={styles.column}>
          <Panel
            title="Участники"
            description={`До ${MAX_INVITES} человек — в бесплатной группе ${GROUP_MAX_MEMBERS} мест вместе с вами.`}
          >
            <MemberLookup
              excludedIds={[user.id, ...members.map((member) => member.id)].map((id) => id.toLowerCase())}
              disabled={limitReached}
              disabledReason="Свободных мест не осталось."
              onSelect={(found) => setMembers((list) => [...list, found])}
            />

            <ul className={styles.members}>
              <li className={styles.member}>
                <Avatar name={user.displayName} avatarUrl={user.avatarUrl} size={36} />
                <span className={styles.memberName}>{user.displayName}</span>
                <Badge tone="gradient">Администратор</Badge>
              </li>
              {members.map((member) => (
                <li key={member.id} className={styles.member}>
                  <Avatar name={member.displayName} avatarUrl={member.avatarUrl} size={36} />
                  <span className={styles.memberName}>{member.displayName}</span>
                  <Badge>Участник</Badge>
                  <button
                    type="button"
                    className={styles.remove}
                    onClick={() => setMembers((list) => list.filter((item) => item.id !== member.id))}
                    aria-label={`Убрать ${member.displayName}`}
                  >
                    <TrashIcon size={16} stroke="currentColor" />
                  </button>
                </li>
              ))}
            </ul>
            <div className={styles.seatsInfo}>
              Занято мест: <strong>{members.length + 1}</strong> из {GROUP_MAX_MEMBERS}
            </div>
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
