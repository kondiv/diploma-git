import { useState } from 'react';
import { useNavigate } from 'react-router';
import { errorMessage } from '../../api/client';
import { notificationTarget } from '../../api/notifications';
import type { AppNotification } from '../../api/types';
import { formatRelative } from '../../utils/format';
import { BellIcon } from '../icons';
import { useToast } from './toastContext';
import { useNotifications } from './useNotifications';
import { usePopover } from './usePopover';
import styles from './NotificationsMenu.module.css';

const TYPE_LABELS: Record<string, string> = {
  GroupInvitation: 'Приглашение в группу',
  DocumentCommentResolved: 'Комментарий решён',
};

/** Колокольчик: журнал уведомлений с сервера, онлайн-обновления через SignalR. */
export function NotificationsMenu() {
  const { items, unreadCount, loaded, error, hubStatus, loadedUnread, reload, markRead, markLoadedRead } =
    useNotifications();
  const { open, toggle, close, ref } = usePopover();
  const navigate = useNavigate();
  const toast = useToast();
  const [markingAll, setMarkingAll] = useState(false);

  const openNotification = async (notification: AppNotification) => {
    const target = notificationTarget(notification);
    close();
    if (target) navigate(target);
    try {
      await markRead(notification);
    } catch (reason) {
      toast.show(errorMessage(reason), 'error');
    }
  };

  const readAll = async () => {
    setMarkingAll(true);
    try {
      await markLoadedRead();
    } catch (reason) {
      toast.show(errorMessage(reason), 'error');
    } finally {
      setMarkingAll(false);
    }
  };

  // Непрочитанные могут быть и за пределами загруженной страницы — тогда кнопка честно говорит «показанные».
  const allUnreadLoaded = loadedUnread >= unreadCount;

  return (
    <div className={styles.wrapper} ref={ref}>
      <button
        type="button"
        className={open ? styles.triggerActive : styles.trigger}
        onClick={() => {
          if (!open) void reload();
          toggle();
        }}
        aria-label={unreadCount ? `Уведомления: ${unreadCount} непрочитанных` : 'Уведомления'}
        aria-expanded={open}
      >
        <BellIcon size={20} stroke="currentColor" />
        {unreadCount > 0 && <span className={styles.count}>{unreadCount > 99 ? '99+' : unreadCount}</span>}
      </button>

      {open && (
        <div className={styles.popover} role="dialog" aria-label="Уведомления">
          <header className={styles.header}>
            <span className={styles.title}>Уведомления</span>
            {loadedUnread > 0 && (
              <button
                type="button"
                className={styles.markAll}
                disabled={markingAll}
                onClick={() => void readAll()}
              >
                {allUnreadLoaded ? 'Прочитать все' : 'Прочитать показанные'}
              </button>
            )}
          </header>

          {hubStatus === 'reconnecting' && (
            <p className={styles.status}>Нет связи для онлайн-обновлений — переподключаемся…</p>
          )}

          {error && !loaded ? (
            <p className={styles.empty}>
              {error}{' '}
              <button type="button" className={styles.markAll} onClick={() => void reload()}>
                Повторить
              </button>
            </p>
          ) : !loaded ? (
            <p className={styles.empty}>Загрузка…</p>
          ) : items.length === 0 ? (
            <p className={styles.empty}>Уведомлений нет.</p>
          ) : (
            <ul className={styles.list}>
              {items.map((item) => {
                const unread = item.readAtUtc === null;
                const target = notificationTarget(item);
                return (
                  <li key={item.id}>
                    <button
                      type="button"
                      className={unread ? styles.itemUnread : styles.item}
                      onClick={() => void openNotification(item)}
                    >
                      {unread && <span className={styles.dot} aria-label="Не прочитано" />}
                      <span className={styles.itemBody}>
                        <span className={styles.itemTitle}>{item.title}</span>
                        <span className={styles.itemText}>{TYPE_LABELS[item.type] ?? 'Уведомление'}</span>
                        <span className={styles.itemMeta}>
                          {formatRelative(item.updatedAtUtc)}
                          {target && <span className={styles.open}>Открыть →</span>}
                        </span>
                      </span>
                    </button>
                  </li>
                );
              })}
            </ul>
          )}
        </div>
      )}
    </div>
  );
}
