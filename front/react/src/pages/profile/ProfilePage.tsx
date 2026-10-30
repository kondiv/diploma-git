import { useRef, useState, type ChangeEvent } from 'react';
import { Link } from 'react-router';
import { errorMessage } from '../../api/client';
import { AVATAR_CONTENT_TYPES, AVATAR_MAX_BYTES, DISPLAY_NAME_MAX_LENGTH } from '../../api/types';
import { invitationsApi } from '../../api/invitations';
import { usersApi } from '../../api/users';
import { useApiQuery } from '../../api/useApiQuery';
import { useCurrentUser } from '../../auth/currentUserContext';
import { AppButton } from '../../components/app/AppButton';
import { Avatar } from '../../components/app/Avatar';
import { Badge } from '../../components/app/Badge';
import { Field, TextInput } from '../../components/app/Field';
import { PageHeader } from '../../components/app/PageHeader';
import { Panel } from '../../components/app/Panel';
import { useToast } from '../../components/app/toastContext';
import { CrownIcon, TrashIcon, UploadIcon } from '../../components/icons';
import { formatDate } from '../../utils/format';
import { ROLE_LABELS, ROLE_TONES } from '../groups/roles';
import styles from './ProfilePage.module.css';

export function ProfilePage() {
  const { user, setUser } = useCurrentUser();
  const toast = useToast();
  const fileInput = useRef<HTMLInputElement>(null);

  const [displayName, setDisplayName] = useState(user.displayName);
  const [savingName, setSavingName] = useState(false);
  const [avatarBusy, setAvatarBusy] = useState<'upload' | 'delete' | null>(null);
  const [avatarError, setAvatarError] = useState<string | null>(null);

  const groups = useApiQuery((signal) => usersApi.getGroups(user.id, signal), [user.id], { sync: ['Group'] });
  // Входящие приглашения доступны только с подтверждённым email.
  const invitations = useApiQuery(
    (signal) => (user.emailVerified ? invitationsApi.listIncoming(signal) : Promise.resolve([])),
    [user.id, user.emailVerified],
    { sync: ['Invitation', 'Group'] },
  );
  const pendingInvitations = (invitations.data ?? []).filter((invitation) => invitation.status === 'Pending');

  const trimmed = displayName.trim();
  const nameChanged = trimmed !== user.displayName;
  const nameError = !trimmed
    ? 'Имя не может быть пустым.'
    : trimmed.length > DISPLAY_NAME_MAX_LENGTH
      ? `Не длиннее ${DISPLAY_NAME_MAX_LENGTH} символов.`
      : null;

  const saveName = async () => {
    setSavingName(true);
    try {
      setUser(await usersApi.updateDisplayName(trimmed));
      toast.show('Имя сохранено.');
    } catch (reason) {
      toast.show(errorMessage(reason), 'error');
    } finally {
      setSavingName(false);
    }
  };

  const uploadAvatar = async (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    event.target.value = '';
    if (!file) return;

    if (!(AVATAR_CONTENT_TYPES as readonly string[]).includes(file.type)) {
      setAvatarError('Подойдёт изображение JPEG, PNG или WebP.');
      return;
    }
    if (file.size > AVATAR_MAX_BYTES) {
      setAvatarError('Файл больше 5 МБ.');
      return;
    }

    setAvatarError(null);
    setAvatarBusy('upload');
    try {
      setUser(await usersApi.uploadAvatar(file));
      toast.show('Аватар обновлён.');
    } catch (reason) {
      setAvatarError(errorMessage(reason));
    } finally {
      setAvatarBusy(null);
    }
  };

  const deleteAvatar = async () => {
    setAvatarBusy('delete');
    try {
      await usersApi.deleteAvatar();
      setUser({ ...user, avatarUrl: null });
      toast.show('Аватар удалён.');
    } catch (reason) {
      setAvatarError(errorMessage(reason));
    } finally {
      setAvatarBusy(null);
    }
  };

  return (
    <>
      <PageHeader
        eyebrow="Аккаунт"
        title="Профиль"
        description={`В BranchEd с ${formatDate(user.createdAtUtc)}`}
      />

      <div className={styles.layout}>
        <div className={styles.column}>
          <Panel title="Фото и имя">
            <div className={styles.avatarRow}>
              <Avatar name={user.displayName} avatarUrl={user.avatarUrl} size={88} />
              <div className={styles.avatarActions}>
                <input
                  ref={fileInput}
                  type="file"
                  accept={AVATAR_CONTENT_TYPES.join(',')}
                  className={styles.fileInput}
                  onChange={(event) => void uploadAvatar(event)}
                />
                <AppButton
                  icon={<UploadIcon size={16} stroke="currentColor" />}
                  onClick={() => fileInput.current?.click()}
                  loading={avatarBusy === 'upload'}
                  disabled={avatarBusy !== null}
                >
                  {user.avatarUrl ? 'Заменить фото' : 'Загрузить фото'}
                </AppButton>
                {user.avatarUrl && (
                  <AppButton
                    variant="ghost"
                    icon={<TrashIcon size={16} stroke="currentColor" />}
                    onClick={() => void deleteAvatar()}
                    loading={avatarBusy === 'delete'}
                    disabled={avatarBusy !== null}
                  >
                    Удалить
                  </AppButton>
                )}
                <p
                  className={avatarError ? styles.avatarError : styles.avatarHint}
                  role={avatarError ? 'alert' : undefined}
                >
                  {avatarError ?? 'JPEG, PNG или WebP до 5 МБ.'}
                </p>
              </div>
            </div>

            <Field
              label="Отображаемое имя"
              hint="Его видят участники ваших групп. Можно ФИО или псевдоним."
              error={nameChanged ? nameError : null}
              counter={{ value: trimmed.length, max: DISPLAY_NAME_MAX_LENGTH }}
            >
              {(id, describedBy) => (
                <div className={styles.inlineRow}>
                  <TextInput
                    id={id}
                    aria-describedby={describedBy}
                    value={displayName}
                    onChange={(event) => setDisplayName(event.target.value)}
                    invalid={nameChanged && Boolean(nameError)}
                  />
                  <AppButton
                    variant="primary"
                    onClick={() => void saveName()}
                    disabled={!nameChanged || Boolean(nameError)}
                    loading={savingName}
                  >
                    Сохранить
                  </AppButton>
                </div>
              )}
            </Field>
          </Panel>

          <Panel
            title="Приглашения в группы"
            description="Администратор группы приглашает по email. Вступление — после того, как вы примете приглашение."
          >
            {!user.emailVerified ? (
              <p className={styles.muted}>
                {user.email
                  ? `Подтвердите email ${user.email} в Keycloak и войдите заново — тогда приглашения на этот адрес появятся здесь.`
                  : 'В учётной записи нет email: приглашения приходят на подтверждённый адрес.'}
              </p>
            ) : invitations.error ? (
              <p className={styles.muted}>{errorMessage(invitations.error)}</p>
            ) : !invitations.data ? (
              <p className={styles.muted}>Загрузка…</p>
            ) : pendingInvitations.length === 0 ? (
              <p className={styles.muted}>Новых приглашений нет. Сообщите администратору группы адрес {user.email}.</p>
            ) : (
              <ul className={styles.groups}>
                {pendingInvitations.map((invitation) => (
                  <li key={invitation.id}>
                    <Link to={`/invitations/${invitation.id}`} className={styles.groupLink}>
                      <span className={styles.groupName}>Приглашение от {formatDate(invitation.updatedAtUtc)}</span>
                      <Badge tone="blue">Открыть</Badge>
                    </Link>
                  </li>
                ))}
              </ul>
            )}
          </Panel>
        </div>

        <div className={styles.column}>
          <Panel title="Учётная запись" description="Логин и почта управляются в Keycloak.">
            <dl className={styles.facts}>
              <div>
                <dt>Логин</dt>
                <dd>@{user.username}</dd>
              </div>
              <div>
                <dt>Email</dt>
                <dd>
                  {user.email ?? 'не указан'}{' '}
                  {user.email && (
                    <Badge tone={user.emailVerified ? 'success' : 'warning'}>
                      {user.emailVerified ? 'подтверждён' : 'не подтверждён'}
                    </Badge>
                  )}
                </dd>
              </div>
            </dl>
          </Panel>

          <Panel title="Мои группы">
            {groups.error ? (
              <p className={styles.muted}>{errorMessage(groups.error)}</p>
            ) : !groups.data ? (
              <p className={styles.muted}>Загрузка…</p>
            ) : groups.data.length === 0 ? (
              <p className={styles.muted}>
                Вы не состоите в группах. <Link to="/app/groups/new">Создать группу</Link>
              </p>
            ) : (
              <ul className={styles.groups}>
                {groups.data.map((membership) => (
                  <li key={membership.groupId}>
                    <Link to={`/app/groups/${membership.groupId}`} className={styles.groupLink}>
                      <span className={styles.groupName}>{membership.groupName}</span>
                      {membership.isAdmin ? (
                        <Badge tone="gradient">
                          <CrownIcon size={11} stroke="#FFFFFF" /> Администратор
                        </Badge>
                      ) : (
                        <Badge tone={ROLE_TONES[membership.role]}>{ROLE_LABELS[membership.role]}</Badge>
                      )}
                    </Link>
                  </li>
                ))}
              </ul>
            )}
          </Panel>
        </div>
      </div>
    </>
  );
}
