import { Button } from '../../../components/ui/Button';
import { CheckList } from '../../../components/ui/CheckList';
import { Container } from '../../../components/ui/Container';
import { GradientRule } from '../../../components/ui/GradientRule';
import { Reveal } from '../../../components/ui/Reveal';
import { SectionHeading } from '../../../components/ui/SectionHeading';
import { comparison } from '../content';
import styles from './Comparison.module.css';

export function Comparison() {
  return (
    <section className={styles.section}>
      <GradientRule />
      <Container maxWidth={900} className={styles.inner}>
        <Reveal>
          <SectionHeading
            eyebrow={comparison.eyebrow}
            title={comparison.title}
            onDark
            maxWidth={900}
            marginBottom={48}
            titleSize={34}
          />
        </Reveal>
        <Reveal variant="scale" className={styles.table}>
          <div className={styles.columnWithout}>
            <span className={styles.labelWithout}>{comparison.without.title}</span>
            <div className={styles.list}>
              <CheckList
                items={comparison.without.items}
                marker="cross"
                tone="muted"
                gap={20}
                fontSize={14.5}
              />
            </div>
          </div>
          <div className={styles.columnWith}>
            <span className={styles.labelWith}>{comparison.with.title}</span>
            <div className={styles.list}>
              <CheckList items={comparison.with.items} tone="ink" gap={20} fontSize={14.5} />
            </div>
          </div>
        </Reveal>
        <Reveal delay={200} className={styles.cta}>
          <Button href="/register?returnTo=/app/documents/new">{comparison.cta}</Button>
        </Reveal>
      </Container>
    </section>
  );
}
