import type { LegalDocument } from '../../content/legal/documents';
import styles from './LegalDocumentView.module.css';

interface LegalDocumentViewProps {
  document: LegalDocument;
}

/** Отрисовка текста юридического документа: вводные абзацы и пронумерованные пункты. */
export function LegalDocumentView({ document }: LegalDocumentViewProps) {
  return (
    <article className={styles.document}>
      {document.intro.map((text) => (
        <p key={text} className={styles.intro}>
          {text}
        </p>
      ))}

      {document.sections.map((section) => (
        <section key={section.number} className={styles.section}>
          {/* У пункта может не быть названия — тогда номер остаётся в тексте абзаца. */}
          {section.title && (
            <h4 className={styles.sectionTitle}>
              <span className={styles.sectionNumber}>{section.number}.</span>
              {section.title}
            </h4>
          )}
          {section.blocks.map((block, index) =>
            block.type === 'paragraph' ? (
              <p key={index} className={styles.paragraph}>
                {block.text}
              </p>
            ) : (
              <ul key={index} className={styles.list}>
                {block.items.map((item) => (
                  <li key={item} className={styles.listItem}>
                    {item}
                  </li>
                ))}
              </ul>
            ),
          )}
        </section>
      ))}
    </article>
  );
}
