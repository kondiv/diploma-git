import type { ReactNode } from 'react';
import { Eyebrow } from './Eyebrow';
import styles from './SectionHeading.module.css';

interface SectionHeadingProps {
  eyebrow: ReactNode;
  title: ReactNode;
  description?: ReactNode;
  onDark?: boolean;
  maxWidth?: number;
  /** Отступ снизу до контента секции. */
  marginBottom?: number;
  titleSize?: number;
}

/** Центрированная шапка секции: подпись, заголовок и необязательное описание. */
export function SectionHeading({
  eyebrow,
  title,
  description,
  onDark = false,
  maxWidth = 700,
  marginBottom = 44,
  titleSize = 36,
}: SectionHeadingProps) {
  return (
    <div className={onDark ? styles.dark : styles.light} style={{ maxWidth, marginBottom }}>
      <Eyebrow onDark={onDark}>{eyebrow}</Eyebrow>
      <h2 className={styles.title} style={{ fontSize: titleSize }}>
        {title}
      </h2>
      {description && <p className={styles.description}>{description}</p>}
    </div>
  );
}
