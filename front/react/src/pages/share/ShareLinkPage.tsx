import { useState } from 'react';
import { useNavigate, useParams } from 'react-router';
import { errorMessage } from '../../api/client';
import { documentsApi } from '../../api/documents';
import { useCurrentUser } from '../../auth/currentUserContext';
import { AppButton } from '../../components/app/AppButton';
import { PageHeader } from '../../components/app/PageHeader';
import { Panel } from '../../components/app/Panel';
import { useToast } from '../../components/app/toastContext';
import { LinkIcon } from '../../components/icons';
import { ACCESS_LEVEL_LABELS } from '../../documents/shareAccess';
import styles from './ShareLinkPage.module.css';

/**
 * Одноразовая ссылка `/share/:token` на личный документ. Открытие страницы ничего не меняет:
 * ссылка активируется только кнопкой, иначе повторная загрузка страницы сожгла бы её впустую.
 */
export function ShareLinkPage() {
  const { token = '' } = useParams();
  const { user } = useCurrentUser();
  const navigate = useNavigate();
  const toast = useToast();
  const [claiming, setClaiming] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const claim = async () => {
    setClaiming(true);
    setError(null);
    try {
      const result = await documentsApi.claimShareLink(token);
      toast.show(`Доступ получен: ${ACCESS_LEVEL_LABELS[result.permission].toLowerCase()}.`);
      navigate(`/app/documents/${result.documentId}`, { replace: true });
    } catch (reason) {
      setError(errorMessage(reason));
      setClaiming(false);
    }
  };

  return (
    <>
      <PageHeader eyebrow="Доступ к документу" title="Приглашение к документу" />
      <Panel>
        <div className={styles.body}>
          <span className={styles.icon} aria-hidden="true">
            <LinkIcon size={22} stroke="currentColor" />
          </span>
          <div className={styles.text}>
            <p>
              Владелец личного документа поделился с вами ссылкой. Доступ будет выдан аккаунту{' '}
              <strong>{user.displayName || user.username}</strong>.
            </p>
            <p className={styles.muted}>
              Ссылка одноразовая: после активации ею больше никто не сможет воспользоваться.
            </p>
          </div>
        </div>
        {error && (
          <p className={styles.error} role="alert">
            {error}
          </p>
        )}
        <div className={styles.actions}>
          <AppButton variant="primary" loading={claiming} onClick={() => void claim()}>
            Получить доступ
          </AppButton>
          <AppButton variant="ghost" to="/app">
            К моим файлам
          </AppButton>
        </div>
      </Panel>
    </>
  );
}
