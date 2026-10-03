import logo from '../../assets/logo-240.png';
import styles from './Logo.module.css';

interface LogoProps {
  /** Высота картинки в пикселях. */
  size?: number;
  /** Размер шрифта текстовой части. */
  fontSize?: number;
  onDark?: boolean;
}

export function Logo({ size = 38, fontSize = 23, onDark = false }: LogoProps) {
  return (
    <a href="#top" className={styles.logo}>
      <img src={logo} alt="BranchEd" style={{ height: size }} />
      <span className={onDark ? styles.wordmarkDark : styles.wordmark} style={{ fontSize }}>
        Branch<span className="grad-text">Ed</span>
      </span>
    </a>
  );
}
