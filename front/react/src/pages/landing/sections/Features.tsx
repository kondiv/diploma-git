import { ClockIcon, ExportIcon, ListIcon } from '../../../components/icons';
import { Container } from '../../../components/ui/Container';
import { Eyebrow } from '../../../components/ui/Eyebrow';
import { Pill } from '../../../components/ui/Pill';
import { Reveal } from '../../../components/ui/Reveal';
import { SectionHeading } from '../../../components/ui/SectionHeading';
import { features } from '../content';
import styles from './Features.module.css';

const compactIcons = {
  list: { Icon: ListIcon, tone: 'violet' },
  clock: { Icon: ClockIcon, tone: 'blue' },
  export: { Icon: ExportIcon, tone: 'violet' },
} as const;

function StylesShowcase() {
  const { styles: item } = features;
  return (
    <div className={styles.showcase}>
      <Reveal variant="left" className={styles.showcaseCopy}>
        <Eyebrow>{item.eyebrow}</Eyebrow>
        <h3 className={styles.showcaseTitle}>{item.title}</h3>
        <p className={styles.showcaseText}>{item.text}</p>
        <div className={styles.tags}>
          {item.tags.map((tag) => (
            <Pill key={tag} className={styles.tag}>
              {tag}
            </Pill>
          ))}
        </div>
      </Reveal>
      <Reveal variant="right" delay={120} className={styles.panelWrap}>
        <div className={styles.panel} aria-hidden="true">
          <div className={styles.presets}>
            {item.presets.map((preset, index) => (
              <Pill key={preset} variant={index === 0 ? 'gradient' : 'outline'}>
                {preset}
              </Pill>
            ))}
          </div>
          <div className={styles.page}>
            <div className={styles.pageTitleLine} style={{ width: '40%', marginBottom: 10 }} />
            <div className={styles.pageTitleLine} style={{ width: '55%', marginBottom: 24 }} />
            <div className={styles.pageLine} style={{ width: '96%' }} />
            <div className={styles.pageLine} style={{ width: '88%' }} />
            <div className={styles.pageLine} style={{ width: '92%' }} />
            <div className={styles.pageLine} style={{ width: '70%', marginBottom: 0 }} />
          </div>
        </div>
      </Reveal>
    </div>
  );
}

function CommentsShowcase() {
  const { comments: item } = features;
  return (
    <div className={styles.showcase}>
      <Reveal variant="left" className={styles.panelWrap}>
        <div className={styles.panel} aria-hidden="true">
          <div className={`${styles.page} ${styles.pageCompact}`}>
            <div className={styles.pageTitleLine} style={{ width: '92%' }} />
            <div className={styles.pageTitleLine} style={{ width: '96%' }} />
            <div className={`${styles.pageTitleLine} ${styles.pageHighlight}`} style={{ width: '74%' }} />
            <div className={styles.pageTitleLine} style={{ width: '88%', marginBottom: 0 }} />
          </div>
          <div className={styles.comment}>
            <div className={`${styles.avatar} grad-bg`}>ПР</div>
            <div className={styles.commentBody}>
              <span className={styles.commentText}>{item.mock.text}</span>
              <span className={styles.commentMeta}>{item.mock.meta}</span>
              <Pill variant="darkViolet" className={styles.commentStatus}>
                {item.mock.status}
              </Pill>
            </div>
          </div>
        </div>
      </Reveal>
      <Reveal variant="right" delay={120} className={styles.showcaseCopy}>
        <Eyebrow>{item.eyebrow}</Eyebrow>
        <h3 className={styles.showcaseTitle}>{item.title}</h3>
        <p className={styles.showcaseText}>{item.text}</p>
        <div className={styles.tags}>
          {item.tags.map((tag) => (
            <Pill key={tag} className={styles.tag}>
              {tag}
            </Pill>
          ))}
        </div>
      </Reveal>
    </div>
  );
}

export function Features() {
  return (
    <section id="features" className={styles.section}>
      <Container className={styles.inner}>
        <Reveal>
          <SectionHeading
            eyebrow={features.eyebrow}
            title={features.title}
            maxWidth={620}
            marginBottom={72}
          />
        </Reveal>
        <StylesShowcase />
        <CommentsShowcase />
      </Container>

      <Container className={styles.compactWrap}>
        <ul className={styles.compact}>
          {features.compact.map((item, index) => {
            const { Icon, tone } = compactIcons[item.icon];
            return (
              <Reveal as="li" key={item.title} delay={index * 120} className={styles.compactItem}>
                <div className={tone === 'blue' ? styles.compactIconBlue : styles.compactIconViolet}>
                  <Icon size={21} stroke={tone === 'blue' ? 'var(--brand-blue)' : 'var(--brand-primary)'} />
                </div>
                <div>
                  <h3 className={styles.compactTitle}>{item.title}</h3>
                  <p className={styles.compactText}>{item.text}</p>
                </div>
              </Reveal>
            );
          })}
        </ul>
      </Container>
    </section>
  );
}
