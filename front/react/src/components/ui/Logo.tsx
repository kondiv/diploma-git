import { Link } from 'react-router';
import { BrandMark } from './BrandMark';
import styles from './Logo.module.css';

interface LogoProps {
  /** Высота картинки в пикселях. */
  size?: number;
  /** Размер шрифта текстовой части. */
  fontSize?: number;
  onDark?: boolean;
  /** Внутренний маршрут; без него логотип ведёт к началу лендинга. */
  to?: string;
}

export function Logo({ size = 38, fontSize = 23, onDark = false, to }: LogoProps) {
  const content = (
    <>
      <BrandMark size={size} onDark={onDark} className={styles.mark} />
      <span className={onDark ? styles.wordmarkDark : styles.wordmark} style={{ fontSize }}>
        Branch<span className="grad-text">Ed</span>
      </span>
    </>
  );

  return to ? (
    <Link to={to} className={styles.logo} aria-label="BranchEd — на главную">
      {content}
    </Link>
  ) : (
    <a href="#top" className={styles.logo} aria-label="BranchEd">
      {content}
    </a>
  );
}
