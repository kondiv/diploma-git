import { Link } from 'react-router';
import { useAuth } from '../../auth/authContext';
import { useCurrentUser } from '../../auth/currentUserContext';
import { LogoutIcon, UserIcon } from '../icons';
import { Avatar } from './Avatar';
import { usePopover } from './usePopover';
import styles from './UserMenu.module.css';

export function UserMenu() {
  const { user } = useCurrentUser();
  const { logout } = useAuth();
  const { open, toggle, close, ref } = usePopover();

  return (
    <div className={styles.wrapper} ref={ref}>
      <button
        type="button"
        className={styles.trigger}
        onClick={toggle}
        aria-label="Меню профиля"
        aria-expanded={open}
      >
        <Avatar name={user.displayName} avatarUrl={user.avatarUrl} size={42} />
      </button>

      {open && (
        <div className={styles.popover} role="menu">
          <div className={styles.identity}>
            <Avatar name={user.displayName} avatarUrl={user.avatarUrl} size={40} />
            <span className={styles.names}>
              <span className={styles.name}>{user.displayName}</span>
              <span className={styles.secondary}>{user.email ?? `@${user.username}`}</span>
            </span>
          </div>
          <Link to="/app/profile" className={styles.item} role="menuitem" onClick={close}>
            <UserIcon size={17} stroke="currentColor" />
            Профиль
          </Link>
          <button type="button" className={styles.item} role="menuitem" onClick={() => void logout()}>
            <LogoutIcon size={17} stroke="currentColor" />
            Выйти
          </button>
        </div>
      )}
    </div>
  );
}
