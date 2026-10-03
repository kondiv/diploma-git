import { useNavigate } from 'react-router';
import { demoNotifications } from '../../demo/demoStore';
import { useDemoData } from '../../demo/useDemoData';
import { formatRelative } from '../../utils/format';
import { BellIcon } from '../icons';
import { Badge } from './Badge';
import { usePopover } from './usePopover';
import styles from './NotificationsMenu.module.css';

/** Колокольчик с уведомлениями. API уведомлений нет — список берётся из демо-данных. */
export function NotificationsMenu() {
  const { notifications } = useDemoData();
  const { open, toggle, close, ref } = usePopover();
  const navigate = useNavigate();
  const unread = notifications.filter((item) => !item.read).length;

  const openNotification = (id: string, documentId: string | null) => {
    demoNotifications.markRead(id);
    close();
    if (documentId) navigate(`/app/documents/${documentId}`);
  };

  return (
    <div className={styles.wrapper} ref={ref}>
      <button
        type="button"
        className={open ? styles.triggerActive : styles.trigger}
        onClick={toggle}
        aria-label={unread ? `Уведомления: ${unread} непрочитанных` : 'Уведомления'}
        aria-expanded={open}
      >
        <BellIcon size={20} stroke="currentColor" />
        {unread > 0 && <span className={styles.count}>{unread}</span>}
      </button>

      {open && (
        <div className={styles.popover} role="dialog" aria-label="Уведомления">
          <header className={styles.header}>
            <span className={styles.title}>Уведомления</span>
            <Badge tone="warning">Демо</Badge>
            {unread > 0 && (
              <button
                type="button"
                className={styles.markAll}
                onClick={() => demoNotifications.markAllRead()}
              >
                Прочитать все
              </button>
            )}
          </header>

          {notifications.length === 0 ? (
            <p className={styles.empty}>Новых уведомлений нет.</p>
          ) : (
            <ul className={styles.list}>
              {notifications.map((item) => (
                <li key={item.id}>
                  <button
                    type="button"
                    className={item.read ? styles.item : styles.itemUnread}
                    onClick={() => openNotification(item.id, item.documentId)}
                  >
                    {!item.read && <span className={styles.dot} aria-label="Не прочитано" />}
                    <span className={styles.itemBody}>
                      <span className={styles.itemTitle}>{item.title}</span>
                      <span className={styles.itemText}>{item.text}</span>
                      <span className={styles.itemMeta}>
                        {formatRelative(item.createdAt)}
                        {item.documentId && <span className={styles.open}>Открыть →</span>}
                      </span>
                    </span>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
    </div>
  );
}
