import { useState } from 'react';
import { ChevronDownIcon } from '../../../components/icons';
import { Container } from '../../../components/ui/Container';
import { GradientRule } from '../../../components/ui/GradientRule';
import { Reveal } from '../../../components/ui/Reveal';
import { SectionHeading } from '../../../components/ui/SectionHeading';
import { faq } from '../content';
import styles from './Faq.module.css';

export function Faq() {
  // В HTML-макете все ответы были раскрыты; здесь — аккордеон с первым открытым вопросом.
  const [openIndex, setOpenIndex] = useState<number | null>(0);

  return (
    <section id="faq" className={styles.section}>
      <GradientRule />
      <Container maxWidth={820} className={styles.inner}>
        <Reveal>
          <SectionHeading eyebrow={faq.eyebrow} title={faq.title} maxWidth={820} marginBottom={48} />
        </Reveal>
        <ul className={styles.list}>
          {faq.items.map((item, index) => {
            const isOpen = openIndex === index;
            const panelId = `faq-panel-${index}`;
            return (
              <Reveal as="li" key={item.question} delay={index * 80} className={styles.item}>
                <button
                  type="button"
                  className={styles.question}
                  aria-expanded={isOpen}
                  aria-controls={panelId}
                  onClick={() => setOpenIndex(isOpen ? null : index)}
                >
                  <h3 className={styles.questionText}>{item.question}</h3>
                  <ChevronDownIcon size={18} className={isOpen ? styles.chevronOpen : styles.chevron} />
                </button>
                <div
                  id={panelId}
                  className={isOpen ? styles.answerOpen : styles.answer}
                  aria-hidden={!isOpen}
                >
                  <p className={styles.answerText}>{item.answer}</p>
                </div>
              </Reveal>
            );
          })}
        </ul>
      </Container>
    </section>
  );
}
