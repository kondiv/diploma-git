import { Container } from '../../../components/ui/Container';
import { Logo } from '../../../components/ui/Logo';
import { legalDocuments } from '../../../content/legal/documents';
import { useLegalDialog } from '../../../features/legal-consent/legalDialogContext';
import { footer } from '../content';
import styles from './Footer.module.css';

export function Footer() {
  const { openDocument } = useLegalDialog();

  return (
    <footer className={styles.footer}>
      <Container className={styles.inner}>
        <div className={styles.grid}>
          <div className={styles.brand}>
            <Logo size={30} fontSize={20} onDark />
            <p className={styles.description}>{footer.description}</p>
          </div>
          <nav className={styles.column} aria-label={footer.product.title}>
            <span className={styles.columnTitle}>{footer.product.title}</span>
            {footer.product.links.map((link) => (
              <a key={link.href} href={link.href} className={styles.link}>
                {link.label}
              </a>
            ))}
          </nav>
          <nav className={styles.column} aria-label={footer.company.title}>
            <span className={styles.columnTitle}>{footer.company.title}</span>
            {footer.company.links.map((link) => (
              <a key={link.href} href={link.href} className={styles.link}>
                {link.label}
              </a>
            ))}
            <span className={styles.link}>{footer.company.contact}</span>
          </nav>
          <nav className={styles.column} aria-label={footer.legal.title}>
            <span className={styles.columnTitle}>{footer.legal.title}</span>
            {legalDocuments.map((doc) => (
              <button
                key={doc.id}
                type="button"
                className={styles.linkButton}
                onClick={() => openDocument(doc.id)}
              >
                {doc.shortTitle}
              </button>
            ))}
          </nav>
        </div>
        <div className={styles.bottom}>
          <span>{footer.copyright}</span>
          <span>{footer.disclaimer}</span>
        </div>
      </Container>
    </footer>
  );
}
