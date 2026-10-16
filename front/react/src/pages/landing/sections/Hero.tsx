import { ArrowRightIcon, BranchIcon, CheckIcon, DocumentIcon } from '../../../components/icons';
import { Button } from '../../../components/ui/Button';
import { Container } from '../../../components/ui/Container';
import { hero } from '../content';
import styles from './Hero.module.css';

const SKELETON_WIDTHS = ['88%', '96%', '70%', '92%', '60%'];

export function Hero() {
  return (
    <section className={`${styles.hero} dot-light`}>
      <div className={styles.glow} aria-hidden="true" />
      <Container className={styles.grid}>
        <div className={styles.copy}>
          <span className={styles.badge} style={{ '--i': 0 } as React.CSSProperties}>
            {hero.badge}
          </span>
          <h1 className={styles.title} style={{ '--i': 1 } as React.CSSProperties}>
            Пишите работу в готовом <span className="grad-text">оформлении</span> — и на связи с руководителем
          </h1>
          <p className={styles.description} style={{ '--i': 2 } as React.CSSProperties}>
            {hero.description}
          </p>
          <div className={styles.actions} style={{ '--i': 3 } as React.CSSProperties}>
            <Button href="/register?returnTo=/app/documents/new">
              {hero.primaryCta}
              <ArrowRightIcon size={18} stroke="#FFFFFF" />
            </Button>
            <a href="#how" className={styles.secondary}>
              {hero.secondaryCta}
            </a>
          </div>
          <ul className={styles.highlights} style={{ '--i': 4 } as React.CSSProperties}>
            {hero.highlights.map((item) => (
              <li key={item} className={styles.highlight}>
                <CheckIcon size={15} />
                {item}
              </li>
            ))}
          </ul>
        </div>

        <div className={styles.mock} aria-hidden="true">
          <div className={`${styles.mockBackdrop} grad-bg`} />
          <div className={styles.mockDoc}>
            <div className={styles.mockDocHeader}>
              <div className={`${styles.mockDocIcon} grad-bg`}>
                <DocumentIcon size={15} stroke="#FFFFFF" />
              </div>
              <span className={styles.mockStyleTag}>{hero.mock.styleTag}</span>
            </div>
            {SKELETON_WIDTHS.map((width, index) => (
              <div
                key={index}
                className={styles.skeleton}
                style={{ width, '--i': index } as React.CSSProperties}
              />
            ))}
          </div>
          <div className={styles.mockComment}>
            <div className={`${styles.mockAvatar} grad-bg`}>ПР</div>
            <span>{hero.mock.comment}</span>
          </div>
          <div className={styles.mockBranch}>
            <BranchIcon size={16} />
            <span>{hero.mock.branch}</span>
          </div>
        </div>
      </Container>
    </section>
  );
}
