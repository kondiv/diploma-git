import { useLayoutEffect, useState } from 'react';
import { Link, NavLink, Outlet, useLocation } from 'react-router';
import { NotificationsMenu } from '../components/app/NotificationsMenu';
import { UserMenu } from '../components/app/UserMenu';
import { BookmarkIcon, BranchIcon, ChevronDownIcon, FilePlusIcon, WandIcon } from '../components/icons';
import { legalDocuments } from '../content/legal/documents';
import { useLegalDialog } from '../features/legal-consent/legalDialogContext';
import styles from './AppLayout.module.css';

const NAV = [
  { to: '/app', label: 'Мои файлы', end: true, icon: FilePlusIcon },
  { to: '/app/groups', label: 'Группы', end: false, icon: BranchIcon },
  { to: '/app/styles', label: 'Стили оформления', end: false, icon: WandIcon },
  { to: '/app/templates', label: 'Шаблоны структуры', end: false, icon: BookmarkIcon },
];

// Свёрнутое меню — личное удобство: выбор хранится в браузере и при его потере меню просто раскрыто.
const SIDEBAR_COLLAPSED_KEY = 'branched:sidebar-collapsed';

function readSidebarCollapsed() {
  try {
    return localStorage.getItem(SIDEBAR_COLLAPSED_KEY) === '1';
  } catch {
    return false;
  }
}

export function AppLayout() {
  const { openDocument } = useLegalDialog();
  const { pathname } = useLocation();
  const editor = /^\/app\/documents\/[^/]+$/.test(pathname) && !/\/(new|import)$/.test(pathname);
  const [menuOpen, setMenuOpen] = useState(false);
  const [collapsed, setCollapsed] = useState(readSidebarCollapsed);
  const toggleCollapsed = () => {
    setCollapsed(!collapsed);
    try {
      localStorage.setItem(SIDEBAR_COLLAPSED_KEY, collapsed ? '0' : '1');
    } catch {
      // Без хранилища выбор действует до перезагрузки страницы.
    }
  };

  // Окна согласия, тосты и порталы рендерятся вне .shell — тема включается на весь документ.
  useLayoutEffect(() => {
    document.documentElement.dataset.workspaceTheme = '';
    return () => { delete document.documentElement.dataset.workspaceTheme; };
  }, []);
  const section = NAV.find((item) => item.end ? pathname === item.to : pathname.startsWith(item.to))?.label ?? (editor ? 'Редактор документа' : 'Рабочее пространство');

  return <>
    <div className={[styles.shell, editor ? styles.editorShell : null, collapsed ? styles.shellCollapsed : null].filter(Boolean).join(' ')}>
      {menuOpen && <button type="button" className={styles.backdrop} aria-label="Закрыть меню" onClick={() => setMenuOpen(false)} />}
      <aside id="workspace-sidebar" className={`${styles.sidebar} ${menuOpen ? styles.sidebarOpen : ''}`} aria-label="Рабочее пространство">
        <button type="button" className={styles.sidebarClose} aria-label="Закрыть боковое меню" onClick={() => setMenuOpen(false)}>×</button>
        <Link to="/app" className={styles.brand} aria-label="BranchEd — мои файлы" onClick={() => setMenuOpen(false)}><span className={styles.brandSymbol}><BranchIcon size={25} stroke="currentColor" /></span><span className={styles.brandText}>BranchEd <small>BETA</small></span></Link>
        <span className={styles.label}>РАБОЧЕЕ ПРОСТРАНСТВО</span>
        <nav className={styles.nav} aria-label="Разделы">
          {NAV.map((item) => <NavLink key={item.to} to={item.to} end={item.end} onClick={() => setMenuOpen(false)}
            aria-label={item.label} title={collapsed ? item.label : undefined}
            className={({ isActive }) => isActive ? styles.navLinkActive : styles.navLink}>
            <item.icon size={18} stroke="currentColor" /><span className={styles.navText}>{item.label}</span>
          </NavLink>)}
        </nav>
        <div className={styles.sidebarBottom}>
          <div className={styles.tip}><strong>Сосредоточьтесь на мысли</strong><p>Оформление — по выбранному стилю.<br />Ваша задача — исследовать.</p></div>
          <button type="button" className={styles.collapseToggle} aria-expanded={!collapsed} aria-controls="workspace-sidebar"
            aria-label={collapsed ? 'Развернуть боковое меню' : 'Свернуть боковое меню'}
            title={collapsed ? 'Развернуть меню' : undefined} onClick={toggleCollapsed}>
            <ChevronDownIcon size={16} stroke="currentColor" /><span className={styles.navText}>Свернуть меню</span>
          </button>
        </div>
      </aside>
      <div className={styles.body}>
        <header className={styles.header}>
          <button type="button" className={styles.menuButton} aria-controls="workspace-sidebar" aria-expanded={menuOpen} onClick={() => setMenuOpen(!menuOpen)}>☰ <span>Меню</span></button>
          <div className={styles.breadcrumb}><Link to="/app">Мои работы</Link><span>/</span>{section}</div>
          <div className={styles.actions}>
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
