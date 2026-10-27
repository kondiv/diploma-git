import { BranchIcon } from '../icons';
import styles from './BrandMark.module.css';

interface BrandMarkProps {
  /** Высота знака в пикселях. */
  size?: number;
  onDark?: boolean;
  className?: string;
}

/** Знак BranchEd — тот же, что в боковой панели приложения. */
export function BrandMark({ size = 38, onDark = false, className }: BrandMarkProps) {
  return (
    <span
      className={[onDark ? styles.markDark : styles.mark, className].filter(Boolean).join(' ')}
      style={{ width: Math.round(size * 0.9), height: size }}
      aria-hidden="true"
    >
      <BranchIcon size={Math.round(size * 0.62)} stroke="currentColor" />
    </span>
  );
}
