import { Button } from '../../../components/ui/Button';
import { Container } from '../../../components/ui/Container';
import { GradientRule } from '../../../components/ui/GradientRule';
import { Reveal } from '../../../components/ui/Reveal';
import { finalCta } from '../content';
import styles from './FinalCta.module.css';

export function FinalCta() {
  return (
    <section id="cta" className={`${styles.section} dot-dark`}>
      <GradientRule />
      <div className={styles.glow} aria-hidden="true" />
      <Container maxWidth={720} className={styles.inner}>
        <Reveal>
          <h2 className={styles.title}>{finalCta.title}</h2>
        </Reveal>
        <Reveal delay={100}>
          <p className={styles.description}>{finalCta.description}</p>
        </Reveal>
        <Reveal variant="scale" delay={200}>
          <Button href="/register?returnTo=/app/documents/new" size="lg" className={styles.button}>
            {finalCta.button}
          </Button>
        </Reveal>
        <Reveal delay={300}>
          <p className={styles.note}>{finalCta.note}</p>
        </Reveal>
      </Container>
    </section>
  );
}
