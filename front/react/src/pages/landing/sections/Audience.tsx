import { GraduationIcon, PeopleIcon } from '../../../components/icons';
import { CheckList } from '../../../components/ui/CheckList';
import { Container } from '../../../components/ui/Container';
import { GradientRule } from '../../../components/ui/GradientRule';
import { Reveal } from '../../../components/ui/Reveal';
import { SectionHeading } from '../../../components/ui/SectionHeading';
import { audience } from '../content';
import styles from './Audience.module.css';

export function Audience() {
  return (
    <section id="audience" className={styles.section}>
      <GradientRule />
      <Container className={styles.inner}>
        <Reveal>
          <SectionHeading eyebrow={audience.eyebrow} title={audience.title} />
        </Reveal>
        <div className={styles.grid}>
          <Reveal variant="left">
            <article className={styles.cardLight}>
              <div className={styles.glowViolet} aria-hidden="true" />
              <div className={`${styles.icon} grad-bg`}>
                <GraduationIcon size={24} stroke="#FFFFFF" />
              </div>
              <h3 className={styles.titleLight}>{audience.member.title}</h3>
              <CheckList items={audience.member.items} tone="light" />
            </article>
          </Reveal>

          <Reveal variant="right" delay={120}>
            <article className={styles.cardDark}>
              <div className={styles.glowBlue} aria-hidden="true" />
              <div className={`${styles.icon} grad-bg`}>
                <PeopleIcon size={24} stroke="#FFFFFF" />
              </div>
              <h3 className={styles.titleDark}>{audience.lead.title}</h3>
              <CheckList items={audience.lead.items} tone="dark" />
            </article>
          </Reveal>
        </div>
      </Container>
    </section>
  );
}
