import { useEffect, useRef, useState, type CSSProperties, type ReactNode } from 'react';
import styles from './Reveal.module.css';

/** Глобальный класс, который вешается на обёртку, когда она попала в viewport. */
export const IN_VIEW_CLASS = 'is-in-view';

type RevealVariant = 'up' | 'left' | 'right' | 'scale' | 'none';

interface RevealProps {
  children: ReactNode;
  /** Направление появления; `none` — только переключает класс для дочерних анимаций. */
  variant?: RevealVariant;
  /** Задержка в миллисекундах (для ступенчатого появления). */
  delay?: number;
  className?: string;
  style?: CSSProperties;
  as?: 'div' | 'li' | 'article';
}

const supportsObserver = typeof IntersectionObserver !== 'undefined';

/**
 * Оборачивает контент и плавно показывает его при первом попадании в область просмотра.
 * Дочерние элементы могут запускать свои анимации по селектору `:global(.is-in-view)`.
 */
export function Reveal({
  children,
  variant = 'up',
  delay = 0,
  className,
  style,
  as: Tag = 'div',
}: RevealProps) {
  const ref = useRef<HTMLElement | null>(null);
  // Без IntersectionObserver показываем контент сразу.
  const [inView, setInView] = useState(!supportsObserver);

  useEffect(() => {
    const node = ref.current;
    if (!node || inView) return;
    const observer = new IntersectionObserver(
      (entries) => {
        if (entries.some((entry) => entry.isIntersecting)) {
          setInView(true);
          observer.disconnect();
        }
      },
      { threshold: 0.15, rootMargin: '0px 0px -8% 0px' },
    );
    observer.observe(node);
    return () => observer.disconnect();
  }, [inView]);

  const classes = [styles.reveal, styles[variant], inView ? IN_VIEW_CLASS : null, className]
    .filter(Boolean)
    .join(' ');

  return (
    <Tag
      ref={ref as never}
      className={classes}
      style={{ ...style, transitionDelay: delay ? `${delay}ms` : undefined }}
    >
      {children}
    </Tag>
  );
}
