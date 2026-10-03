import { Link, useNavigate } from 'react-router';
import { AppButton } from '../../components/app/AppButton';
import { Badge } from '../../components/app/Badge';
import { DemoNotice } from '../../components/app/DemoNotice';
import { PageHeader } from '../../components/app/PageHeader';
import { useToast } from '../../components/app/toastContext';
import { PlusIcon } from '../../components/icons';
import { demoStyles } from '../../demo/demoStore';
import { elementCss } from '../../demo/styleCss';
import { SYSTEM_STYLE_ID } from '../../demo/styleDefaults';
import { useDemoData } from '../../demo/useDemoData';
import type { DemoStyle } from '../../demo/types';
import { formatDate } from '../../utils/format';
import styles from './StylesPage.module.css';

function StyleCard({ style, usage }: { style: DemoStyle; usage: number }) {
  return (
    <Link to={`/app/styles/${style.id}`} className={styles.card}>
      <div className={styles.sample} aria-hidden="true">
        <p style={{ ...elementCss(style.elements['heading-1']), margin: 0, textIndent: 0, fontSize: '11pt' }}>
          1 Анализ предметной области
        </p>
        <p style={{ ...elementCss(style.elements.body), margin: '4pt 0 0', fontSize: '8pt' }}>
          Развитие беспилотных авиационных систем привело к появлению новых задач в области навигации.
        </p>
      </div>
      <div className={styles.cardBody}>
        <span className={styles.name}>{style.name}</span>
        <span className={styles.meta}>
          {style.isSystem ? <Badge tone="violet">Системный</Badge> : <Badge>Мой</Badge>}
          <span>{usage > 0 ? `в ${usage} док.` : 'не используется'}</span>
          {!style.isSystem && <span>изм. {formatDate(style.updatedAt)}</span>}
        </span>
      </div>
    </Link>
  );
}

export function StylesPage() {
  const { documents } = useDemoData();
  const navigate = useNavigate();
  const toast = useToast();

  const createStyle = () => {
    const copy = demoStyles.duplicate(SYSTEM_STYLE_ID);
    toast.show('Создана копия системного стиля — настройте её.');
    navigate(`/app/styles/${copy.id}`);
  };

  return (
    <>
      <PageHeader
        eyebrow="Оформление"
        title="Стили"
        description="Стиль задаёт шрифты, отступы, нумерацию и подписи. Системный профиль ГОСТ 7.32-2017 изменить нельзя — создайте копию."
        actions={
          <AppButton variant="primary" icon={<PlusIcon size={18} stroke="#FFFFFF" />} onClick={createStyle}>
            Новый стиль
          </AppButton>
        }
      />
      <DemoNotice>
        API стилей в бэкенде пока нет: собственные стили хранятся только в этом браузере.
      </DemoNotice>

      <div className={styles.grid}>
        {demoStyles.list().map((style) => (
          <StyleCard
            key={style.id}
            style={style}
            usage={documents.filter((doc) => doc.styleId === style.id).length}
          />
        ))}
      </div>
    </>
  );
}
