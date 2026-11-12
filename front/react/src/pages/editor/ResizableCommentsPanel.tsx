import { useEffect, useRef, useState, type ReactNode } from 'react';
import styles from './ServerEditorPage.module.css';

const WIDTH_KEY = 'editor.commentsWidth';
const DEFAULT_WIDTH = 400;

function savedWidth() {
  try {
    const value = Number(localStorage.getItem(WIDTH_KEY));
    return Number.isFinite(value) && value >= 320 && value <= 640 ? value : DEFAULT_WIDTH;
  } catch { return DEFAULT_WIDTH; }
}

/** Панель сохраняет выбранную ширину, но оставляет место документу при сужении окна. */
export function ResizableCommentsPanel({ children }: { children: ReactNode }) {
  const panel = useRef<HTMLDivElement>(null);
  const drag = useRef<{ x: number; width: number } | null>(null);
  const [preferredWidth, setPreferredWidth] = useState(savedWidth);
  const [limits, setLimits] = useState({ min: 320, max: 640 });
  const clamp = (value: number) => Math.min(limits.max, Math.max(limits.min, value));
  const width = clamp(preferredWidth);

  useEffect(() => {
    const workspace = panel.current?.parentElement;
    if (!workspace) return;
    const measure = () => {
      const available = workspace.clientWidth;
      const max = Math.max(1, Math.min(640, Math.floor(window.innerWidth <= 1050 ? available * 0.92 : available - 480)));
      setLimits({ min: Math.min(320, max), max });
    };
    const observer = new ResizeObserver(measure);
    observer.observe(workspace);
    window.addEventListener('resize', measure);
    measure();
    return () => { observer.disconnect(); window.removeEventListener('resize', measure); };
  }, []);

  useEffect(() => {
    const timer = setTimeout(() => {
      try { localStorage.setItem(WIDTH_KEY, String(preferredWidth)); } catch { /* Настройка необязательна. */ }
    }, 250);
    return () => clearTimeout(timer);
  }, [preferredWidth]);

  return <div ref={panel} className={styles.commentsPanel} style={{ width }}>
    <div className={styles.commentsResize} role="separator" tabIndex={0}
      aria-label="Ширина панели комментариев" aria-orientation="vertical" aria-controls="document-comments"
      aria-valuemin={limits.min} aria-valuemax={limits.max} aria-valuenow={width}
      aria-valuetext={`${width} пикселей`}
      title="Перетащите границу, чтобы изменить ширину. Двойной щелчок — сброс."
      onDoubleClick={() => setPreferredWidth(DEFAULT_WIDTH)}
      onPointerDown={event => {
        if (event.button !== 0) return;
        event.preventDefault();
        event.currentTarget.focus();
        event.currentTarget.setPointerCapture(event.pointerId);
        drag.current = { x: event.clientX, width };
      }}
      onPointerMove={event => {
        if (drag.current) setPreferredWidth(clamp(drag.current.width + drag.current.x - event.clientX));
      }}
      onPointerUp={event => {
        drag.current = null;
        if (event.currentTarget.hasPointerCapture(event.pointerId)) event.currentTarget.releasePointerCapture(event.pointerId);
      }}
      onPointerCancel={() => { if (drag.current) setPreferredWidth(drag.current.width); drag.current = null; }}
      onLostPointerCapture={() => { drag.current = null; }}
      onKeyDown={event => {
        const step = event.shiftKey ? 50 : 20;
        const next = event.key === 'ArrowLeft' ? width + step : event.key === 'ArrowRight' ? width - step
          : event.key === 'Home' ? limits.min : event.key === 'End' ? limits.max : null;
        if (next !== null) { event.preventDefault(); setPreferredWidth(clamp(next)); }
      }} />
    {children}
  </div>;
}
