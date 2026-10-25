import { useState } from 'react';
import { createPortal } from 'react-dom';
import type { bibliographySources } from '../../documents/bibliography';
import styles from './SourcePicker.module.css';

export interface SourcePickerTarget { blockId: string; offset: number; left: number; top: number }

export function SourcePicker({ target, sources, onChoose, onCreate, onClose }: {
  target: SourcePickerTarget; sources: ReturnType<typeof bibliographySources>;
  onChoose: (id: string) => void; onCreate: (text: string) => void; onClose: () => void;
}) {
  const [query, setQuery] = useState('');
  const [description, setDescription] = useState('');
  return createPortal(<aside role="dialog" aria-label="Выбор источника" className={styles.picker}
    style={{ left: Math.max(8, Math.min(target.left, window.innerWidth - 368)), top: Math.max(8, Math.min(target.top, window.innerHeight - 390)) }}
    onKeyDown={event => { if (event.key === 'Escape') { event.preventDefault(); onClose(); } }}>
    <header><strong>Ссылка на источник</strong><button type="button" aria-label="Закрыть выбор источника" onClick={onClose}>×</button></header>
    <input autoFocus aria-label="Поиск источника" placeholder="Номер или название источника" value={query} onChange={event => setQuery(event.target.value)} />
    <div className={styles.results}>
      {sources.filter(source => `${source.number} ${source.text}`.toLocaleLowerCase().includes(query.toLocaleLowerCase())).map(source =>
        <button type="button" key={source.id} onClick={() => onChoose(source.id)}>[{source.number}] {source.text || 'Источник без описания'}</button>)}
      {!sources.length && <p>Пока нет источников. Добавьте первый ниже.</p>}
    </div>
    <form onSubmit={event => { event.preventDefault(); if (description.trim()) onCreate(description); }}>
      <label>Новый источник<textarea aria-label="Описание нового источника" value={description} maxLength={10000} rows={3}
        placeholder="Автор. Название. Год. Ссылка — если есть." onChange={event => setDescription(event.target.value)} /></label>
      <button type="submit" disabled={!description.trim()}>Создать и вставить ссылку</button>
    </form>
  </aside>, document.body);
}
