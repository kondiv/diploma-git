import { NavLink, Outlet } from 'react-router';
import { AppButton } from '../components/app/AppButton';
import { NotificationsMenu } from '../components/app/NotificationsMenu';
import { UserMenu } from '../components/app/UserMenu';
import { FilePlusIcon, PlusIcon } from '../components/icons';
import { GradientRule } from '../components/ui/GradientRule';
import { Logo } from '../components/ui/Logo';
import { legalDocuments } from '../content/legal/documents';
import { useLegalDialog } from '../features/legal-consent/legalDialogContext';
import styles from './AppLayout.module.css';

const NAV = [
  { to: '/app', label: 'Мои файлы', end: true },
  { to: '/app/groups', label: 'Группы', end: false },
  { to: '/app/styles', label: 'Стили', end: false },
];

/** Оболочка страниц после входа: шапка в стиле лендинга и область контента. */
export function AppLayout() {
  const { openDocument } = useLegalDialog();

  return (
    <div className={styles.shell}>
      <header className={styles.header}>
        <div className={styles.headerInner}>
          <Logo to="/app" size={34} fontSize={21} />

          <nav className={styles.nav} aria-label="Разделы">
            {NAV.map((item) => (
              <NavLink
                key={item.to}
                to={item.to}
                end={item.end}
                className={({ isActive }) => (isActive ? styles.navLinkActive : styles.navLink)}
              >
                {item.label}
              </NavLink>
            ))}
          </nav>

          <div className={styles.actions}>
            <AppButton
              to="/app/groups/new"
              variant="ghost"
              size="sm"
              icon={<PlusIcon size={16} stroke="currentColor" />}
            >
              <span className={styles.hideNarrow}>Создать группу</span>
            </AppButton>
            <AppButton
              to="/app/documents/new"
              variant="primary"
              size="sm"
              icon={<FilePlusIcon size={17} stroke="#FFFFFF" />}
            >
              <span className={styles.hideNarrow}>Создать файл</span>
            </AppButton>
            <NotificationsMenu />
            <UserMenu />
          </div>
        </div>
        <GradientRule />
      </header>

      <main className={`${styles.main} dot-light`}>
        <div className={styles.content}>
          <Outlet />
        </div>
      </main>

      <footer className={styles.footer}>
        <span>© 2026 BranchEd</span>
        <nav className={styles.footerLinks} aria-label="Документы">
          {legalDocuments.map((doc) => (
            <button key={doc.id} type="button" onClick={() => openDocument(doc.id)}>
              {doc.shortTitle}
            </button>
          ))}
        </nav>
      </footer>
    </div>
  );
}
