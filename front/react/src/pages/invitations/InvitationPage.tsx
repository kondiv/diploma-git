import { useState } from 'react';
import { useNavigate, useParams } from 'react-router';
import { ApiError, errorMessage } from '../../api/client';
import { invitationsApi } from '../../api/invitations';
import type { Invitation } from '../../api/types';
import { usersApi } from '../../api/users';
import { useApiQuery } from '../../api/useApiQuery';
import { useAuth } from '../../auth/authContext';
import { useCurrentUser } from '../../auth/currentUserContext';
import { AppButton } from '../../components/app/AppButton';
import { Badge } from '../../components/app/Badge';
import { PageHeader } from '../../components/app/PageHeader';
import { Panel } from '../../components/app/Panel';
import { ErrorState, LoadingState } from '../../components/app/StateViews';
import { useToast } from '../../components/app/toastContext';
import { formatDate } from '../../utils/format';
import { expiryLabel, INVITATION_STATUS_LABELS, INVITATION_STATUS_TONES } from '../groups/invitations';
import styles from './InvitationPage.module.css';

/**
 * Адресная ссылка приглашения `/invitations/:id` (её выдаёт backend в `invitationUrl`).
 * Открытие страницы ничего не меняет: вступление — только по явной кнопке «Принять».
 */
export function InvitationPage() {
  const { invitationId = '' } = useParams();
  const { user, setUser } = useCurrentUser();
  const { logout, refresh } = useAuth();
  const navigate = useNavigate();
  const toast = useToast();
  const [busy, setBusy] = useState<'accept' | 'reject' | 'refresh' | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);

  const query = useApiQuery(
    (signal) => invitationsApi.get(invitationId, signal),
    [invitationId, user.id, user.emailVerified],
    { sync: ['Invitation', 'Group'] },
  );

  /** После подтверждения email в Keycloak нужен новый access token и обновлённый профиль. */
  const refreshEmail = async () => {
    setBusy('refresh');
    try {
      if (!(await refresh())) {
        toast.show('Не удалось обновить сессию — войдите заново.', 'error');
        return;
      }
      const me = await usersApi.getMe();
      setUser(me);
      if (!me.emailVerified) toast.show('Email всё ещё не подтверждён в Keycloak.', 'error');
    } catch (reason) {
      toast.show(errorMessage(reason), 'error');
    } finally {
      setBusy(null);
    }
  };

  const respond = async (accept: boolean) => {
    setBusy(accept ? 'accept' : 'reject');
    setActionError(null);
    try {
      const result = await (accept ? invitationsApi.accept(invitationId) : invitationsApi.reject(invitationId));
      if (accept) {
        toast.show('Вы вступили в группу.');
        navigate(`/app/groups/${result.groupId}`, { replace: true });
      } else {
        query.setData(result);
        toast.show('Приглашение отклонено.');
      }
    } catch (reason) {
      setActionError(errorMessage(reason));
      // Срок истёк или приглашение отменили, пока страница была открыта.
      if (reason instanceof ApiError && (reason.status === 404 || reason.status === 409)) query.reload();
    } finally {
      setBusy(null);
    }
  };

  const header = <PageHeader eyebrow="Приглашение" title="Приглашение в группу" />;

  if (query.error) {
    const notFound = query.error instanceof ApiError && query.error.status === 404;
    if (notFound && !user.emailVerified) {
      return (
        <>
          {header}
          <Panel
            title="Подтвердите email"
            description="Приглашение может открыть только адресат с подтверждённым email."
          >
            <p className={styles.text}>
              {user.email
                ? `Ваш email ${user.email} ещё не подтверждён. Подтвердите его в Keycloak, затем обновите сессию.`
                : 'В учётной записи не указан email. Добавьте и подтвердите его в Keycloak.'}
            </p>
            <div className={styles.actions}>
              <AppButton variant="primary" loading={busy === 'refresh'} onClick={() => void refreshEmail()}>
                Я подтвердил email
              </AppButton>
              <AppButton variant="ghost" onClick={() => void logout()}>
                Войти другим аккаунтом
              </AppButton>
            </div>
          </Panel>
        </>
      );
    }
    if (notFound) {
      return (
        <>
          {header}
          <Panel title="Приглашение недоступно">
            <p className={styles.text}>
              Приглашение не найдено. Возможно, оно адресовано другому email (вы вошли как{' '}
              <strong>{user.email ?? `@${user.username}`}</strong>), отменено или удалено после истечения срока.
              Попросите администратора группы отправить новое.
            </p>
            <div className={styles.actions}>
              <AppButton to="/app/groups" variant="ghost">
                К моим группам
              </AppButton>
              <AppButton variant="ghost" onClick={() => void logout()}>
                Войти другим аккаунтом
              </AppButton>
            </div>
          </Panel>
        </>
      );
    }
    return (
      <>
        {header}
        <ErrorState error={query.error} title="Не удалось открыть приглашение" onRetry={query.reload} />
      </>
    );
  }

  if (!query.data) return <LoadingState label="Открываем приглашение…" />;

  return (
    <>
      {header}
      <InvitationDetails invitation={query.data} busy={busy} error={actionError} onRespond={respond} />
    </>
  );
}

interface InvitationDetailsProps {
  invitation: Invitation;
  busy: string | null;
  error: string | null;
  onRespond: (accept: boolean) => void;
}

function InvitationDetails({ invitation, busy, error, onRespond }: InvitationDetailsProps) {
  const pending = invitation.status === 'Pending';
  const expiry = expiryLabel(invitation);

  return (
    <Panel
      title={
        <span className={styles.title}>
          Вас приглашают в группу{' '}
          <Badge tone={INVITATION_STATUS_TONES[invitation.status]}>
            {INVITATION_STATUS_LABELS[invitation.status]}
          </Badge>
        </span>
      }
      description={`Приглашение для ${invitation.email} от ${formatDate(invitation.updatedAtUtc)}${expiry ? `, действует ${expiry}` : ''}.`}
    >
      {pending ? (
        <>
          <p className={styles.text}>
            После принятия вы вступите в группу с ролью «Участник». Другие роли назначает администратор или
            руководитель группы.
          </p>
          {error && (
            <p className={styles.error} role="alert">
              {error}
            </p>
          )}
          <div className={styles.actions}>
            <AppButton
              variant="primary"
              loading={busy === 'accept'}
              disabled={busy !== null}
              onClick={() => onRespond(true)}
            >
              Принять приглашение
            </AppButton>
            <AppButton
              variant="ghost"
              loading={busy === 'reject'}
              disabled={busy !== null}
              onClick={() => onRespond(false)}
            >
              Отклонить
            </AppButton>
          </div>
        </>
      ) : invitation.status === 'Accepted' ? (
        <div className={styles.actions}>
          <p className={styles.text}>Приглашение уже принято.</p>
          <AppButton to={`/app/groups/${invitation.groupId}`} variant="primary">
            Открыть группу
          </AppButton>
        </div>
      ) : (
        <p className={styles.text}>
          {invitation.status === 'Expired'
            ? 'Срок приглашения истёк. Попросите администратора группы отправить его повторно.'
            : invitation.status === 'Cancelled'
              ? 'Приглашение отменено администратором группы.'
              : 'Вы отклонили это приглашение. Чтобы вступить, попросите новое.'}
        </p>
      )}
    </Panel>
  );
}
