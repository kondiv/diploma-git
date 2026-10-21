import type { DocumentSection } from '../../api/models/documentTemplates';

export function TemplateSectionsEditor({ sections, onChange }: {
  sections: DocumentSection[]; onChange: (sections: DocumentSection[]) => void;
}) {
  const replace = (index: number, next: DocumentSection) => onChange(sections.map((section, i) => i === index ? next : section));
  const move = (index: number, offset: number) => {
    const next = [...sections]; [next[index], next[index + offset]] = [next[index + offset], next[index]]; onChange(next);
  };
  return <div>
    {sections.map((section, index) => <div key={section.key} style={{ display: 'flex', flexWrap: 'wrap', gap: 8, marginBottom: 12 }}>
      <input aria-label={`Название раздела ${index + 1}`} value={section.title} maxLength={200} placeholder="Название раздела"
        onChange={(event) => replace(index, { ...section, title: event.target.value })} />
      <select aria-label={`Тип раздела ${index + 1}`} value={section.kind === 'Chapter' ? `Heading${section.headingLevel ?? 1}` : section.kind}
        onChange={(event) => replace(index, { ...section, kind: event.target.value.startsWith('Heading') ? 'Chapter' : event.target.value as DocumentSection['kind'],
          headingLevel: event.target.value.startsWith('Heading') ? Number(event.target.value.slice(7)) : null })}>
        <option value="TableOfContents">Содержание</option><option value="Structural">Структурный заголовок</option>
        {[1, 2, 3, 4, 5, 6, 7, 8, 9].map((level) => <option key={level} value={`Heading${level}`}>Заголовок {level}</option>)}
        <option value="Bibliography">Список источников</option><option value="Appendix">Приложение</option>
      </select>
      <button type="button" disabled={index === 0} onClick={() => move(index, -1)} aria-label={`Поднять раздел ${index + 1}`}>↑</button>
      <button type="button" disabled={index === sections.length - 1} onClick={() => move(index, 1)} aria-label={`Опустить раздел ${index + 1}`}>↓</button>
      <button type="button" onClick={() => onChange(sections.filter((_, i) => i !== index))}>Удалить раздел</button>
    </div>)}
    <button type="button" disabled={sections.length >= 200} onClick={() => onChange([...sections, {
      key: `section-${crypto.randomUUID()}`, title: 'Новый раздел', kind: 'Chapter', headingLevel: 1, required: true, repeatable: false, children: [],
    }])}>Добавить раздел</button>
  </div>;
}
