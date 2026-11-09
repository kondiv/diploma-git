import { useState } from 'react';
import { errorMessage } from '../../api/client';
import {
  documentsApi,
  shareLinkToken,
  shareLinkUrl,
  type DocumentAccessLevel,
  type DocumentShareLink,
} from '../../api/documents';
import { useApiQuery } from '../../api/useApiQuery';
import { AppButton } from '../../components/app/AppButton';
import { Avatar } from '../../components/app/Avatar';
import { Badge } from '../../components/app/Badge';
import { Field, Select, TextInput } from '../../components/app/Field';
import { useToast } from '../../components/app/toastContext';
import { CopyIcon, LinkIcon } from '../../components/icons';
import { ACCESS_LEVEL_LABELS, ACCESS_LEVELS, highestAccess } from '../../documents/shareAccess';
import { formatDate } from '../../utils/format';
import panel from './ServerEditorPage.module.css';
import styles from './DocumentSharing.module.css';

/** Персональный доступ к личному документу: кто уже получил права и выдача одноразовой ссылки. */
export function DocumentSharing({ documentId, hideTitle = false }: { documentId: string; hideTitle?: boolean }) {
  const toast = useToast();
  const users = useApiQuery((signal) => documentsApi.listUsers(documentId, signal), [documentId]);
  const [permission, setPermission] = useState<DocumentAccessLevel>('View');
  const [created, setCreated] = useState<{ url: string; link: DocumentShareLink } | null>(null);
  const [creating, setCreating] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const create = async () => {
    setCreating(true);
    setError(null);
    try {
      const link = await documentsApi.createShareLink(documentId, permission);
      const token = shareLinkToken(link.link);
      setCreated({ url: token ? shareLinkUrl(token) : link.link, link });
    } catch (reason) {
      setError(errorMessage(reason));
    } finally {
      setCreating(false);
    }
  };

  const copy = async () => {
    if (!created) return;
    try {
      await navigator.clipboard.writeText(created.url);
      toast.show('Ссылка скопирована.');
    } catch {
      toast.show('Не удалось скопировать — выделите ссылку вручную.', 'error');
    }
  };

  const others = users.data?.filter((user) => !user.isOwner) ?? [];

  return (
    <section className={panel.actions} aria-label="Доступ к документу">
      {!hideTitle && <span className={panel.sideTitle}>Доступ</span>}

      {users.error ? (
        <p className={styles.error}>
          {errorMessage(users.error)}{' '}
          <button type="button" className={panel.inlineAction} onClick={users.reload}>
            Повторить
          </button>
        </p>
      ) : !users.data ? (
        <p className={panel.actionsHint}>Загружаем список…</p>
      ) : others.length === 0 ? (
        <p className={panel.actionsHint}>Доступ пока есть только у вас.</p>
      ) : (
        <ul className={styles.users}>
          {others.map((user) => {
            const level = highestAccess(user);
            return (
              <li key={user.userId} className={styles.user}>
                <Avatar name={user.name} size={28} />
                <span className={styles.userInfo}>
                  <span className={styles.userName}>{user.name}</span>
                  {level && (
                    <Badge tone={level === 'View' ? 'neutral' : 'blue'}>{ACCESS_LEVEL_LABELS[level]}</Badge>
                  )}
                </span>
              </li>
            );
          })}
        </ul>
      )}

      <div className={styles.form}>
        <Field label="Уровень доступа по ссылке">
          {(id) => (
            <Select
              id={id}
              value={permission}
              onChange={(event) => setPermission(event.target.value as DocumentAccessLevel)}
            >
              {ACCESS_LEVELS.map((level) => (
                <option key={level} value={level}>
                  {ACCESS_LEVEL_LABELS[level]}
                </option>
              ))}
            </Select>
          )}
        </Field>
        <AppButton
          size="sm"
          variant="primary"
          loading={creating}
          icon={<LinkIcon size={15} stroke="currentColor" />}
          onClick={() => void create()}
        >
          Создать ссылку
        </AppButton>
      </div>

      {error && (
        <p className={styles.error} role="alert">
          {error}
        </p>
      )}

      {created && (
        <div className={styles.result}>
          <div className={styles.linkRow}>
            <TextInput
              readOnly
              aria-label="Ссылка доступа"
              value={created.url}
              className={styles.linkInput}
              onFocus={(event) => event.currentTarget.select()}
            />
            <button
              type="button"
              className={styles.copy}
              onClick={() => void copy()}
              aria-label="Скопировать ссылку"
              title="Скопировать"
            >
              <CopyIcon size={16} stroke="currentColor" />
            </button>
          </div>
          <p className={panel.actionsHint}>
            {ACCESS_LEVEL_LABELS[created.link.permission]}. Ссылка одноразовая: доступ получит первый, кто
            откроет её после входа. Действует до {formatDate(created.link.expiresAtUtc)}.
          </p>
        </div>
      )}
    </section>
  );
}
