import { useState } from 'react';
import { Link, useNavigate } from 'react-router';
import { errorMessage } from '../../api/client';
import { stylesApi, type DocumentStyle } from '../../api/documents';
import { useApiQuery } from '../../api/useApiQuery';
import { AppButton } from '../../components/app/AppButton';
import { Badge } from '../../components/app/Badge';
import { PageHeader } from '../../components/app/PageHeader';
import { ErrorState, LoadingState } from '../../components/app/StateViews';
import { useToast } from '../../components/app/toastContext';
import { PlusIcon } from '../../components/icons';
import { elementCss } from '../../demo/styleCss';
import { styleFromServer } from '../../documents/serverModel';
import styles from './StylesPage.module.css';

function StyleCard({ style }: { style: DocumentStyle }) {
  const preview = styleFromServer(style);
  return (
    <Link to={`/app/styles/${style.id}`} className={styles.card}>
      <div className={styles.sample} aria-hidden="true">
        <p style={{ ...elementCss(preview.elements['heading-1']), margin: 0, textIndent: 0, fontSize: '11pt' }}>
          Анализ предметной области
        </p>
        <p style={{ ...elementCss(preview.elements.body), margin: '4pt 0 0', fontSize: '8pt' }}>
          Развитие беспилотных авиационных систем привело к появлению новых задач в области навигации.
        </p>
      </div>
      <div className={styles.cardBody}>
        <span className={styles.name}>{style.name}</span>
        <span className={styles.meta}>
          {style.isSystem ? (
            <Badge tone="violet">Системный</Badge>
          ) : style.groupId ? (
            <Badge tone="blue">Групповой</Badge>
          ) : (
            <Badge>Личный</Badge>
          )}
        </span>
      </div>
    </Link>
  );
}

export function StylesPage() {
  const navigate = useNavigate();
  const toast = useToast();
  const list = useApiQuery((signal) => stylesApi.list(signal), []);
  const [creating, setCreating] = useState(false);

  // Новый стиль — личная копия системного профиля; системный стиль изменить нельзя.
  const createStyle = async () => {
    const system = list.data?.find((style) => style.isSystem);
    if (!system) return;
    setCreating(true);
    try {
      const copy = await stylesApi.create(`${system.name} (копия)`, system.definition);
      toast.show('Создана копия системного стиля — настройте её.');
      navigate(`/app/styles/${copy.id}`);
    } catch (reason) {
      toast.show(errorMessage(reason), 'error');
      setCreating(false);
    }
  };

  return (
    <>
      <PageHeader
        eyebrow="Оформление"
        title="Стили"
        description="Стиль задаёт поля страницы, шрифты и отступы абзацев и заголовков. Системный профиль ГОСТ 7.32-2017 изменить нельзя — создайте копию."
        actions={
          <AppButton
            variant="primary"
            icon={<PlusIcon size={18} stroke="#FFFFFF" />}
            onClick={() => void createStyle()}
            loading={creating}
            disabled={!list.data?.some((style) => style.isSystem)}
          >
            Новый стиль
          </AppButton>
        }
      />

      {list.error ? (
        <ErrorState error={list.error} title="Не удалось загрузить стили" onRetry={list.reload} />
      ) : !list.data ? (
        <LoadingState label="Загружаем стили…" />
      ) : (
        <div className={styles.grid}>
          {list.data.map((style) => (
            <StyleCard key={style.id} style={style} />
          ))}
        </div>
      )}
    </>
  );
}
