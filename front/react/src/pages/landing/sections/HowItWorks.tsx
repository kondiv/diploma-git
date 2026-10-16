import { Container } from '../../../components/ui/Container';
import { GradientRule } from '../../../components/ui/GradientRule';
import { Reveal } from '../../../components/ui/Reveal';
import { SectionHeading } from '../../../components/ui/SectionHeading';
import { howItWorks } from '../content';
import styles from './HowItWorks.module.css';

export function HowItWorks() {
  return (
    <section id="how" className={`${styles.section} dot-light`}>
      <GradientRule />
      <Container className={styles.inner}>
        <Reveal>
          <SectionHeading
            eyebrow={howItWorks.eyebrow}
            title={howItWorks.title}
            maxWidth={620}
            marginBottom={64}
          />
        </Reveal>
        <Reveal variant="none" className={styles.track}>
          <div className={styles.line} aria-hidden="true" />
          <ol className={styles.steps}>
            {howItWorks.steps.map((step, index) => (
              <Reveal as="li" key={step.title} delay={index * 140} className={styles.step}>
                <div className={`${styles.number} grad-bg`}>{index + 1}</div>
                <h3 className={styles.title}>{step.title}</h3>
                <p className={styles.text}>{step.text}</p>
              </Reveal>
            ))}
          </ol>
        </Reveal>
      </Container>
    </section>
  );
}
