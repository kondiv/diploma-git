import { useState } from 'react';
import { errorMessage } from '../../api/client';
import { invitationsApi } from '../../api/invitations';
import type { Invitation } from '../../api/types';
import { useApiQuery } from '../../api/useApiQuery';
import { AppButton } from '../../components/app/AppButton';
import { Badge } from '../../components/app/Badge';
import { ConfirmDialog } from '../../components/app/ConfirmDialog';
import { ErrorState, LoadingState } from '../../components/app/StateViews';
import { useToast } from '../../components/app/toastContext';
import { formatDate } from '../../utils/format';
import { InviteForm } from './InviteForm';
import { expiryLabel, INVITATION_STATUS_LABELS, INVITATION_STATUS_TONES } from './invitations';
import styles from './GroupInvitationsPanel.module.css';

interface GroupInvitationsPanelProps {
  groupId: string;
}

/** Приглашения группы: отправка, повторная отправка, отмена и адресная ссылка. Для администратора и Manager. */
export function GroupInvitationsPanel({ groupId }: GroupInvitationsPanelProps) {
  const toast = useToast();
  const query = useApiQuery((signal) => invitationsApi.listForGroup(groupId, signal), [groupId], { sync: ['Group', 'Invitation'] });
  const [busy, setBusy] = useState<string | null>(null);
  const [cancelling, setCancelling] = useState<Invitation | null>(null);

  /** Заменяет приглашение ответом мутации; новое добавляет в начало списка. */
  const upsert = (invitation: Invitation) =>
    query.setData((previous = []) => [invitation, ...previous.filter((item) => item.id !== invitation.id)]);

  const invite = async (email: string, lifetime: number | null) => {
    const invitation = await invitationsApi.send(groupId, email, lifetime);
    upsert(invitation);
    toast.show(`Приглашение для ${invitation.email} отправлено.`);
  };

  const resend = async (invitation: Invitation) => {
    setBusy(invitation.id);
    try {
      upsert(await invitationsApi.resend(groupId, invitation.id, invitation.lifetime));
      toast.show('Приглашение отправлено повторно, срок отсчитан заново.');
    } catch (reason) {
      toast.show(errorMessage(reason), 'error');
    } finally {
      setBusy(null);
    }
  };

  const copyLink = async (invitation: Invitation) => {
    try {
      await navigator.clipboard.writeText(invitation.invitationUrl);
      toast.show('Ссылка скопирована. Принять приглашение сможет только адресат.');
    } catch {
      toast.show('Не удалось скопировать ссылку.', 'error');
    }
  };

  const invitations = query.data ?? [];

  return (
    <div className={styles.panel}>
      <h3 className={styles.title}>Пригласить участника</h3>
      <InviteForm onInvite={invite} />

      {query.error ? (
        <ErrorState error={query.error} title="Не удалось загрузить приглашения" onRetry={query.reload} />
      ) : query.isLoading && !query.data ? (
        <LoadingState label="Загружаем приглашения…" />
      ) : (
        invitations.length > 0 && (
          <ul className={styles.list} aria-label="Приглашения группы">
            {invitations.map((invitation) => {
              const pending = invitation.status === 'Pending';
              const expiry = expiryLabel(invitation);
              return (
                <li key={invitation.id} className={styles.item}>
                  <div className={styles.info}>
                    <span className={styles.email}>{invitation.email}</span>
                    <span className={styles.meta}>
                      <Badge tone={INVITATION_STATUS_TONES[invitation.status]}>
                        {INVITATION_STATUS_LABELS[invitation.status]}
                      </Badge>
                      <span>отправлено {formatDate(invitation.updatedAtUtc)}</span>
                      {expiry && <span>· {expiry}</span>}
                    </span>
                  </div>
                  <div className={styles.actions}>
                    {pending && (
                      <AppButton size="sm" variant="ghost" onClick={() => void copyLink(invitation)}>
                        Ссылка
                      </AppButton>
                    )}
                    {(pending || invitation.status === 'Expired') && (
                      <AppButton
                        size="sm"
                        variant="ghost"
                        loading={busy === invitation.id}
                        onClick={() => void resend(invitation)}
                      >
                        Отправить снова
                      </AppButton>
                    )}
                    {pending && (
                      <AppButton size="sm" variant="danger" onClick={() => setCancelling(invitation)}>
                        Отменить
                      </AppButton>
                    )}
                  </div>
                </li>
              );
            })}
          </ul>
        )
      )}

      {cancelling && (
        <ConfirmDialog
          title="Отменить приглашение?"
          description={
            <>
              Ссылка для <strong>{cancelling.email}</strong> перестанет работать. Пригласить снова можно в любой
              момент.
            </>
          }
          confirmLabel="Отменить приглашение"
          tone="danger"
          onClose={() => setCancelling(null)}
          onConfirm={async () => {
            upsert(await invitationsApi.cancel(groupId, cancelling.id));
            setCancelling(null);
            toast.show('Приглашение отменено.');
          }}
        />
      )}
    </div>
  );
}
