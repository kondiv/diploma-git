import { Link } from 'react-router';
import { Button } from '../../../components/ui/Button';
import { Container } from '../../../components/ui/Container';
import { GradientRule } from '../../../components/ui/GradientRule';
import { Logo } from '../../../components/ui/Logo';
import { navLinks } from '../content';
import styles from './Header.module.css';

export function Header() {
  return (
    <header id="top" className={styles.header}>
      <Container className={styles.inner}>
        <Logo />
        <nav className={styles.nav} aria-label="Разделы страницы">
          {navLinks.map((link) => (
            <a key={link.href} href={link.href} className={styles.link}>
              {link.label}
            </a>
          ))}
        </nav>
        <div className={styles.actions}>
          <Link to="/login" className={styles.login}>
            Войти
          </Link>
          <Button href="/register" size="sm">
            Начать бесплатно
          </Button>
        </div>
      </Container>
      <GradientRule />
    </header>
  );
}
