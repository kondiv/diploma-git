import { useState } from 'react';
import { useNavigate, useParams } from 'react-router';
import { errorMessage } from '../../api/client';
import { groupsApi } from '../../api/groups';
import {
  GROUP_MAX_MEMBERS,
  GROUP_NAME_MAX_LENGTH,
  type Group,
  type GroupDetails,
  type GroupMemberSummary,
  type GroupRole,
} from '../../api/types';
import { useApiQuery } from '../../api/useApiQuery';
import { useCurrentUser } from '../../auth/currentUserContext';
import { AppButton } from '../../components/app/AppButton';
import { Avatar } from '../../components/app/Avatar';
import { Badge } from '../../components/app/Badge';
import { ConfirmDialog } from '../../components/app/ConfirmDialog';
import { Field, Select, Switch, TextInput } from '../../components/app/Field';
import { PageHeader } from '../../components/app/PageHeader';
import { Panel } from '../../components/app/Panel';
import { ErrorState, LoadingState } from '../../components/app/StateViews';
import { useToast } from '../../components/app/toastContext';
import { CrownIcon } from '../../components/icons';
import { formatDate, plural } from '../../utils/format';
import { MemberLookup } from './MemberLookup';
import { ROLE_DESCRIPTIONS, ROLE_LABELS, ROLE_TONES, STATUS_LABELS } from './roles';
import styles from './GroupPage.module.css';

type PendingDialog =
  | { kind: 'remove'; member: GroupMemberSummary }
  | { kind: 'leave' }
  | { kind: 'transfer'; member: GroupMemberSummary }
  | { kind: 'delete' }
  | null;

const ASSIGNABLE_ROLES: GroupRole[] = ['Member', 'Reviewer', 'Manager'];

export function GroupPage() {
  const { groupId = '' } = useParams();
  const { user } = useCurrentUser();
  const navigate = useNavigate();
  const toast = useToast();

  const query = useApiQuery((signal) => groupsApi.get(groupId, signal), [groupId]);
  const [dialog, setDialog] = useState<PendingDialog>(null);
  const [busy, setBusy] = useState<string | null>(null);

  if (query.error) return <ErrorState error={query.error} title="Группа недоступна" onRetry={query.reload} />;
  if (!query.data) return <LoadingState label="Загружаем группу…" />;

  const group = query.data;
  const me = group.members.find((member) => member.userId === user.id);
  const isAdmin = group.adminUserId === user.id;
  const canManage = isAdmin || me?.role === 'Manager';
  const isActive = group.status === 'Active';
  const pendingAdmin = group.members.find((member) => member.userId === group.pendingAdminUserId);
  const status = STATUS_LABELS[group.status];

  /** Обновляет поля группы ответом мутации, не перезапрашивая участников. */
  const mergeGroup = (updated: Group) =>
    query.setData((previous) => ({ ...(previous as GroupDetails), ...updated }));

  /** Выполняет действие с индикатором и уведомлением; ошибку сервера показывает тостом. */
  const run = async (key: string, action: () => Promise<void>, success?: string) => {
    setBusy(key);
    try {
      await action();
      if (success) toast.show(success);
    } catch (reason) {
      toast.show(errorMessage(reason), 'error');
    } finally {
      setBusy(null);
    }
  };

  const changeRole = (member: GroupMemberSummary, role: GroupRole) =>
    run(
      `role-${member.userId}`,
      async () => {
        await groupsApi.changeMemberRole(group.id, member.userId, role);
        // Назначение руководителя может снять роль с прежнего — проще перечитать состав.
        query.reload();
      },
      `${member.name}: ${ROLE_LABELS[role].toLowerCase()}.`,
    );

  return (
    <>
      <PageHeader
        back={{ to: '/app/groups', label: 'Все группы' }}
        eyebrow="Группа"
        title={group.name}
        description={`Создана ${formatDate(group.createdAtUtc)} · ${plural(group.members.length, ['участник', 'участника', 'участников'])} из ${GROUP_MAX_MEMBERS}`}
        actions={
          <div className={styles.headerBadges}>
            {isAdmin && (
              <Badge tone="gradient">
                <CrownIcon size={12} stroke="#FFFFFF" /> Вы администратор
              </Badge>
            )}
            {me && !isAdmin && (
              <Badge tone={ROLE_TONES[me.role]}>Вы — {ROLE_LABELS[me.role].toLowerCase()}</Badge>
            )}
            {status && <Badge tone="warning">{status}</Badge>}
          </div>
        }
      />

      {group.pendingAdminUserId === user.id && (
        <div className={styles.banner}>
          <div>
            <strong>Вам передают администрирование группы.</strong>
            <p>После принятия вы станете администратором, а ваша текущая роль сменится на «Участник».</p>
          </div>
          <div className={styles.bannerActions}>
            <AppButton
              variant="ghost"
              loading={busy === 'reject'}
              onClick={() =>
                void run(
                  'reject',
                  async () => mergeGroup(await groupsApi.rejectAdministrationTransfer(group.id)),
                  'Передача отклонена.',
                )
              }
            >
              Отклонить
            </AppButton>
            <AppButton
              variant="primary"
              loading={busy === 'accept'}
              onClick={() =>
                void run(
                  'accept',
                  async () => {
                    await groupsApi.acceptAdministrationTransfer(group.id);
                    query.reload();
                  },
                  'Теперь вы администратор группы.',
                )
              }
            >
              Принять
            </AppButton>
          </div>
        </div>
      )}

      {isAdmin && pendingAdmin && (
        <div className={styles.bannerMuted}>
          <p>
            Ожидается, что <strong>{pendingAdmin.name}</strong> примет администрирование. До этого права
            остаются у вас.
          </p>
          <AppButton
            variant="ghost"
            size="sm"
            loading={busy === 'cancel'}
            onClick={() =>
              void run(
                'cancel',
                async () => mergeGroup(await groupsApi.cancelAdministrationTransfer(group.id)),
                'Передача отменена.',
              )
            }
          >
            Отменить передачу
          </AppButton>
        </div>
      )}

      <div className={styles.layout}>
        <Panel
          className={styles.membersPanel}
          title="Участники"
          description={canManage ? 'Назначайте роли и управляйте составом группы.' : undefined}
        >
          <ul className={styles.members}>
            {group.members.map((member) => {
              const isSelf = member.userId === user.id;
              const memberIsAdmin = member.isAdmin;
              // Администратор не занимает назначаемую роль, а себе роль не меняют.
              const canEditRole = canManage && isActive && !isSelf && !memberIsAdmin;
              const canRemove = canManage && isActive && !isSelf && !memberIsAdmin;
              const canTransfer = isAdmin && isActive && !isSelf && !group.pendingAdminUserId;

              return (
                <li key={member.userId} className={styles.member}>
                  <Avatar name={member.name} avatarUrl={isSelf ? user.avatarUrl : null} size={44} />
                  <div className={styles.memberInfo}>
                    <span className={styles.memberName}>
                      {member.name}
                      {isSelf && <span className={styles.you}> (вы)</span>}
                    </span>
                    <span className={styles.memberBadges}>
                      {memberIsAdmin && (
                        <Badge tone="gradient">
                          <CrownIcon size={11} stroke="#FFFFFF" /> Администратор
                        </Badge>
                      )}
                      {!memberIsAdmin && !canEditRole && (
                        <Badge tone={ROLE_TONES[member.role]}>{ROLE_LABELS[member.role]}</Badge>
                      )}
                      {member.userId === group.pendingAdminUserId && (
                        <Badge tone="warning">Ждёт передачи</Badge>
                      )}
                    </span>
                  </div>

                  <div className={styles.memberActions}>
                    {canEditRole && (
                      <Select
                        className={styles.roleSelect}
                        value={member.role}
                        disabled={busy === `role-${member.userId}`}
                        onChange={(event) => void changeRole(member, event.target.value as GroupRole)}
                        aria-label={`Роль: ${member.name}`}
                        title={ROLE_DESCRIPTIONS[member.role]}
                      >
                        {ASSIGNABLE_ROLES.map((role) => (
                          <option key={role} value={role}>
                            {ROLE_LABELS[role]}
                          </option>
                        ))}
                      </Select>
                    )}
                    {canTransfer && (
                      <AppButton
                        size="sm"
                        variant="ghost"
                        onClick={() => setDialog({ kind: 'transfer', member })}
                      >
                        Сделать администратором
                      </AppButton>
                    )}
                    {canRemove && (
                      <AppButton
                        size="sm"
                        variant="danger"
                        onClick={() => setDialog({ kind: 'remove', member })}
                      >
                        Исключить
                      </AppButton>
                    )}
                  </div>
                </li>
              );
            })}
          </ul>

          {canManage && isActive && (
            <div className={styles.addMember}>
              <h3 className={styles.subTitle}>Добавить участника</h3>
              <MemberLookup
                excludedIds={group.members.map((member) => member.userId.toLowerCase())}
                disabled={group.members.length >= GROUP_MAX_MEMBERS}
                disabledReason={`В группе уже ${GROUP_MAX_MEMBERS} человек — это максимум бесплатного тарифа.`}
                onSelect={async (found) => {
                  await groupsApi.addMember(group.id, found.id);
                  toast.show(`${found.displayName} добавлен(а) в группу.`);
                  query.reload();
                }}
              />
            </div>
          )}

          <dl className={styles.roleLegend}>
            {ASSIGNABLE_ROLES.map((role) => (
              <div key={role}>
                <dt>{ROLE_LABELS[role]}</dt>
                <dd>{ROLE_DESCRIPTIONS[role]}</dd>
              </div>
            ))}
          </dl>
        </Panel>

        <div className={styles.side}>
          {canManage && isActive && <SettingsPanel group={group} onUpdated={mergeGroup} />}

          {!isAdmin && me && (
            <Panel title="Выйти из группы" description="Ваши групповые работы останутся в группе.">
              <AppButton variant="danger" onClick={() => setDialog({ kind: 'leave' })}>
                Выйти из группы
              </AppButton>
            </Panel>
          )}

          {isAdmin && (
            <Panel
              tone="danger"
              title="Удаление группы"
              description="Удалить группу может только администратор. Действие необратимо."
            >
              <AppButton
                variant="danger"
                onClick={() => setDialog({ kind: 'delete' })}
                disabled={group.status === 'Deleting'}
              >
                Удалить группу
              </AppButton>
            </Panel>
          )}
        </div>
      </div>

      {dialog?.kind === 'remove' && (
        <ConfirmDialog
          title="Исключить участника?"
          description={
            <>
              <strong>{dialog.member.name}</strong> потеряет доступ к группе. Его работы останутся в группе.
            </>
          }
          confirmLabel="Исключить"
          tone="danger"
          onClose={() => setDialog(null)}
          onConfirm={async () => {
            await groupsApi.removeMember(group.id, dialog.member.userId);
            setDialog(null);
            toast.show(`${dialog.member.name} исключён(а) из группы.`);
            query.reload();
          }}
        />
      )}

      {dialog?.kind === 'transfer' && (
        <ConfirmDialog
          title="Передать администрирование?"
          description={
            <>
              <strong>{dialog.member.name}</strong> получит предложение стать администратором. Пока он не
              примет его, права остаются у вас. После принятия вы станете участником группы.
            </>
          }
          confirmLabel="Отправить предложение"
          onClose={() => setDialog(null)}
          onConfirm={async () => {
            mergeGroup(await groupsApi.requestAdministrationTransfer(group.id, dialog.member.userId));
            setDialog(null);
            toast.show('Предложение отправлено.');
          }}
        />
      )}

      {dialog?.kind === 'leave' && (
        <ConfirmDialog
          title="Выйти из группы?"
          description="Работы, созданные в группе, останутся в ней. Вернуться можно только по новому добавлению."
          confirmLabel="Выйти"
          tone="danger"
          onClose={() => setDialog(null)}
          onConfirm={async () => {
            await groupsApi.removeMember(group.id, user.id);
            toast.show(`Вы вышли из группы «${group.name}».`);
            navigate('/app/groups', { replace: true });
          }}
        />
      )}

      {dialog?.kind === 'delete' && (
        <ConfirmDialog
          title="Удалить группу?"
          description="Участники потеряют доступ к группе. Отменить удаление нельзя."
          confirmLabel="Удалить навсегда"
          tone="danger"
          confirmationText={group.name}
          onClose={() => setDialog(null)}
          onConfirm={async () => {
            await groupsApi.remove(group.id, group.name);
            toast.show(`Группа «${group.name}» удалена.`);
            navigate('/app/groups', { replace: true });
          }}
        />
      )}
    </>
  );
}

function SettingsPanel({ group, onUpdated }: { group: GroupDetails; onUpdated: (group: Group) => void }) {
  const toast = useToast();
  const [name, setName] = useState(group.name);
  const [savingName, setSavingName] = useState(false);
  const [savingVisibility, setSavingVisibility] = useState(false);

  const trimmed = name.trim();
  const nameError = !trimmed
    ? 'Название не может быть пустым.'
    : trimmed.length > GROUP_NAME_MAX_LENGTH
      ? `Не длиннее ${GROUP_NAME_MAX_LENGTH} символов.`
      : null;
  const nameChanged = trimmed !== group.name;

  const saveName = async () => {
    setSavingName(true);
    try {
      onUpdated(await groupsApi.rename(group.id, trimmed));
      toast.show('Название сохранено.');
    } catch (reason) {
      toast.show(errorMessage(reason), 'error');
    } finally {
      setSavingName(false);
    }
  };

  const toggleVisibility = async (value: boolean) => {
    setSavingVisibility(true);
    try {
      onUpdated(await groupsApi.setMemberDocumentVisibility(group.id, value));
      toast.show(value ? 'Участники видят работы друг друга.' : 'Участники видят только свои работы.');
    } catch (reason) {
      toast.show(errorMessage(reason), 'error');
    } finally {
      setSavingVisibility(false);
    }
  };

  return (
    <Panel title="Настройки">
      <Field
        label="Название"
        error={nameChanged ? nameError : null}
        counter={{ value: trimmed.length, max: GROUP_NAME_MAX_LENGTH }}
      >
        {(id, describedBy) => (
          <div className={styles.renameRow}>
            <TextInput
              id={id}
              aria-describedby={describedBy}
              value={name}
              onChange={(event) => setName(event.target.value)}
              invalid={nameChanged && Boolean(nameError)}
            />
            <AppButton
              onClick={() => void saveName()}
              disabled={!nameChanged || Boolean(nameError)}
              loading={savingName}
            >
              Сохранить
            </AppButton>
          </div>
        )}
      </Field>
      <Switch
        checked={group.membersCanViewDocuments}
        onChange={(value) => void toggleVisibility(value)}
        disabled={savingVisibility}
        label="Участники видят работы друг друга"
        description="Только чтение, без комментариев и правок. Проверяющие и руководитель видят все работы всегда."
      />
    </Panel>
  );
}
