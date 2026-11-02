import { useLayoutEffect, useState } from 'react';
import { Link, NavLink, Outlet, useLocation } from 'react-router';
import { AppButton } from '../components/app/AppButton';
import { NotificationsMenu } from '../components/app/NotificationsMenu';
import { UserMenu } from '../components/app/UserMenu';
import { BookmarkIcon, BranchIcon, FilePlusIcon, PlusIcon, UploadIcon, WandIcon } from '../components/icons';
import { useCurrentUser } from '../auth/currentUserContext';
import { legalDocuments } from '../content/legal/documents';
import { useLegalDialog } from '../features/legal-consent/legalDialogContext';
import styles from './AppLayout.module.css';

const NAV = [
  { to: '/app', label: 'Мои файлы', end: true, icon: FilePlusIcon },
  { to: '/app/groups', label: 'Группы', end: false, icon: BranchIcon },
  { to: '/app/styles', label: 'Стили оформления', end: false, icon: WandIcon },
  { to: '/app/templates', label: 'Шаблоны структуры', end: false, icon: BookmarkIcon },
];

export function AppLayout() {
  const { openDocument } = useLegalDialog();
  const { user } = useCurrentUser();
  const { pathname } = useLocation();
  const editor = /^\/app\/documents\/[^/]+$/.test(pathname) && !/\/(new|import)$/.test(pathname);
  const [menuOpen, setMenuOpen] = useState(false);

  // Окна согласия, тосты и порталы рендерятся вне .shell — тема включается на весь документ.
  useLayoutEffect(() => {
    document.documentElement.dataset.workspaceTheme = '';
    return () => { delete document.documentElement.dataset.workspaceTheme; };
  }, []);
  const section = NAV.find((item) => item.end ? pathname === item.to : pathname.startsWith(item.to))?.label ?? (editor ? 'Редактор документа' : 'Рабочее пространство');

  return <>
    <div className={`${styles.shell} ${editor ? styles.editorShell : ''}`}>
      {menuOpen && <button type="button" className={styles.backdrop} aria-label="Закрыть меню" onClick={() => setMenuOpen(false)} />}
      <aside id="workspace-sidebar" className={`${styles.sidebar} ${menuOpen ? styles.sidebarOpen : ''}`} aria-label="Рабочее пространство">
        <button type="button" className={styles.sidebarClose} aria-label="Закрыть боковое меню" onClick={() => setMenuOpen(false)}>×</button>
        <Link to="/app" className={styles.brand} onClick={() => setMenuOpen(false)}><span className={styles.brandSymbol}><BranchIcon size={25} stroke="currentColor" /></span>BranchEd <small>BETA</small></Link>
        <Link to="/app/groups" className={styles.workspace} onClick={() => setMenuOpen(false)}>
          <span className={styles.workspaceIcon}>{user.displayName.slice(0, 1)}</span><span><strong>Моё пространство</strong><small>Учебные и научные работы</small></span><span aria-hidden="true">⌄</span>
        </Link>
        <span className={styles.label}>РАБОЧЕЕ ПРОСТРАНСТВО</span>
        <nav className={styles.nav} aria-label="Разделы">
          {NAV.map((item) => <NavLink key={item.to} to={item.to} end={item.end} onClick={() => setMenuOpen(false)}
            className={({ isActive }) => isActive ? styles.navLinkActive : styles.navLink}>
            <item.icon size={18} stroke="currentColor" />{item.label}
          </NavLink>)}
        </nav>
        <div className={styles.sidebarBottom}>
          <div className={styles.tip}><strong>Сосредоточьтесь на мысли</strong><p>Оформление — по выбранному стилю.<br />Ваша задача — исследовать.</p></div>
          <Link to="/app/profile" className={styles.profile} onClick={() => setMenuOpen(false)}><span className={styles.workspaceIcon}>{user.displayName.slice(0, 1)}</span><span><strong>{user.displayName}</strong><small>Личный профиль</small></span></Link>
        </div>
      </aside>
      <div className={styles.body}>
        <header className={styles.header}>
          <button type="button" className={styles.menuButton} aria-controls="workspace-sidebar" aria-expanded={menuOpen} onClick={() => setMenuOpen(!menuOpen)}>☰ <span>Меню</span></button>
          <div className={styles.breadcrumb}><Link to="/app">Мои работы</Link><span>/</span>{section}</div>
          <div className={styles.actions}>
            <AppButton to="/app/groups/new" aria-label="Создать группу" variant="ghost" size="sm" icon={<PlusIcon size={16} stroke="currentColor" />}><span className={styles.hideNarrow}>Создать группу</span></AppButton>
            <AppButton to="/app/documents/import" aria-label="Загрузить документ" variant="ghost" size="sm" icon={<UploadIcon size={16} stroke="currentColor" />}><span className={styles.hideNarrow}>Загрузить</span></AppButton>
            <AppButton to="/app/documents/new" aria-label="Новый документ" variant="primary" size="sm" icon={<FilePlusIcon size={17} stroke="currentColor" />}><span className={styles.hideNarrow}>Новый документ</span></AppButton>
            <NotificationsMenu /><UserMenu />
          </div>
        </header>
        <main className={styles.main}><div className={styles.content}><Outlet /></div></main>
        {!editor && <footer className={styles.footer}><span>© 2026 BranchEd</span><nav className={styles.footerLinks} aria-label="Документы">
          {legalDocuments.map((doc) => <button key={doc.id} type="button" onClick={() => openDocument(doc.id)}>{doc.shortTitle}</button>)}
        </nav></footer>}
      </div>
    </div>
  </>;
}
