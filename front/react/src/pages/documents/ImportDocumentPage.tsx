import { useState, type DragEvent } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router';
import { errorMessage } from '../../api/client';
import { DOCUMENT_TITLE_MAX_LENGTH, documentsApi, stylesApi, type DocumentStyle } from '../../api/documents';
import { usersApi } from '../../api/users';
import { useApiQuery } from '../../api/useApiQuery';
import { useCurrentUser } from '../../auth/currentUserContext';
import { AppButton } from '../../components/app/AppButton';
import { Badge } from '../../components/app/Badge';
import { Field, Select, TextInput } from '../../components/app/Field';
import { PageHeader } from '../../components/app/PageHeader';
import { Panel } from '../../components/app/Panel';
import { Spinner } from '../../components/app/Spinner';
import { useToast } from '../../components/app/toastContext';
import { DocumentIcon, PenIcon, UploadIcon, WandIcon } from '../../components/icons';
import { importDocx, type DetectedParagraph, type DocxImportResult } from '../../documents/docxImport';
import { styleDefinitionFromDocx } from '../../documents/styleFromDocx';
import { DocxImportError } from '../../documents/zip';
import { plural } from '../../utils/format';
import styles from './CreateDocumentPage.module.css';
import importStyles from './ImportDocumentPage.module.css';

const PERSONAL = 'personal';
const ALIGNMENT_LABELS = {
  Left: 'по левому краю',
  Center: 'по центру',
  Right: 'по правому краю',
  Justify: 'по ширине',
} as const;

const formatNumber = (value: number) => value.toLocaleString('ru-RU', { maximumFractionDigits: 1 });

function describeParagraph(paragraph: DetectedParagraph | undefined) {
  if (!paragraph) return null;
  const parts = [
    paragraph.fontFamily,
    paragraph.fontSizePt && `${formatNumber(paragraph.fontSizePt)} пт`,
    paragraph.alignment && ALIGNMENT_LABELS[paragraph.alignment],
    paragraph.lineSpacing &&
      (paragraph.lineSpacing.mode === 'Multiple'
        ? `интервал ${formatNumber(paragraph.lineSpacing.value)}`
        : `интервал ${formatNumber(paragraph.lineSpacing.value)} пт`),
    paragraph.firstLineIndentMm ? `отступ ${formatNumber(paragraph.firstLineIndentMm)} мм` : null,
  ].filter(Boolean);
  return parts.length ? parts.join(', ') : null;
}

/** Базовый стиль для «стиля на основе документа»: системный ГОСТ 7.32, иначе любой системный. */
function baseStyle(list: DocumentStyle[]) {
  const system = list.filter((style) => style.isSystem);
  return system.find((style) => style.name.includes('7.32')) ?? system[0] ?? list[0];
}

/**
 * `/app/documents/import`: загрузка .docx. Файл разбирается в браузере, пользователь выбирает,
 * создать ли стиль по оформлению файла или применить один из доступных стилей; затем создаётся
 * документ и сохраняется его содержимое.
 */
export function ImportDocumentPage() {
  const { user } = useCurrentUser();
  const navigate = useNavigate();
  const toast = useToast();
  const [searchParams] = useSearchParams();
  const groups = useApiQuery((signal) => usersApi.getGroups(user.id, signal), [user.id], { sync: ['Group'] });

  const [fileName, setFileName] = useState<string | null>(null);
  const [parsing, setParsing] = useState(false);
  const [parseError, setParseError] = useState<string | null>(null);
  const [result, setResult] = useState<DocxImportResult | null>(null);
  const [dragging, setDragging] = useState(false);

  const [title, setTitle] = useState('');
  const [space, setSpace] = useState(searchParams.get('group') ?? PERSONAL);
  const [mode, setMode] = useState<'new' | 'existing'>('new');
  const [styleName, setStyleName] = useState('');
  const [styleId, setStyleId] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [submitError, setSubmitError] = useState<{ message: string; documentId?: string } | null>(null);

  const styleList = useApiQuery(
    (signal) => (space === PERSONAL ? stylesApi.list(signal) : stylesApi.listForGroup(space, signal)),
    [space],
  );
  const selectedGroup = groups.data?.find((group) => group.groupId === space);
  const availableStyles = (styleList.data ?? []).filter(
    (style) =>
      style.isSystem ||
      (space === PERSONAL ? style.groupId === null : style.groupId === selectedGroup?.groupId),
  );
  const effectiveStyleId = availableStyles.some((style) => style.id === styleId)
    ? styleId
    : (availableStyles.find((style) => style.isSystem)?.id ?? null);
  // Стиль группы создают администратор и руководитель; участник выбирает из готовых.
  const canCreateGroupStyle = !selectedGroup || selectedGroup.isAdmin || selectedGroup.role === 'Manager';
  const effectiveMode = canCreateGroupStyle ? mode : 'existing';

  const trimmedTitle = title.trim();
  const trimmedStyleName = styleName.trim();
  const canSubmit =
    Boolean(result) &&
    Boolean(trimmedTitle) &&
    !submitting &&
    (effectiveMode === 'new'
      ? Boolean(trimmedStyleName) && Boolean(styleList.data?.length)
      : Boolean(effectiveStyleId));

  const choose = async (file: File | undefined) => {
    if (!file) return;
    setFileName(file.name);
    setParsing(true);
    setParseError(null);
    setResult(null);
    setSubmitError(null);
    try {
      const parsed = await importDocx(file);
      setResult(parsed);
      setTitle(parsed.title);
      setStyleName(`Стиль «${parsed.title}»`.slice(0, 200));
    } catch (reason) {
      setParseError(
        reason instanceof DocxImportError
          ? reason.message
          : 'Не удалось прочитать файл. Проверьте, что это документ Word (.docx).',
      );
    } finally {
      setParsing(false);
    }
  };

  const handleDrop = (event: DragEvent) => {
    event.preventDefault();
    setDragging(false);
    void choose(event.dataTransfer.files[0]);
  };

  const submit = async () => {
    if (!result || !canSubmit) return;
    setSubmitting(true);
    setSubmitError(null);
    let documentId: string | undefined;
    try {
      let targetStyleId = effectiveStyleId;
      if (effectiveMode === 'new') {
        const definition = styleDefinitionFromDocx(baseStyle(styleList.data!).definition, result.formatting);
        const created = selectedGroup
          ? await stylesApi.createForGroup(selectedGroup.groupId, trimmedStyleName, definition)
          : await stylesApi.create(trimmedStyleName, definition);
        targetStyleId = created.id;
      }
      const title = trimmedTitle.slice(0, DOCUMENT_TITLE_MAX_LENGTH);
      const document = selectedGroup
        ? await documentsApi.createForGroup(selectedGroup.groupId, title, targetStyleId)
        : await documentsApi.create(title, targetStyleId);
      documentId = document.id;
      await documentsApi.update(document.id, { content: { blocks: result.blocks } });
      toast.show(`Документ «${document.title}» загружен.`);
      navigate(`/app/documents/${document.id}`);
    } catch (reason) {
      setSubmitError({
        message: documentId
          ? `Документ создан, но текст не сохранился: ${errorMessage(reason)}`
          : errorMessage(reason),
        documentId,
      });
      setSubmitting(false);
    }
  };

  const stats = result?.stats;
  const summary =
    stats &&
    [
      stats.paragraphs && plural(stats.paragraphs, ['абзац', 'абзаца', 'абзацев']),
      stats.headings && plural(stats.headings, ['заголовок', 'заголовка', 'заголовков']),
      stats.listItems && plural(stats.listItems, ['пункт списка', 'пункта списка', 'пунктов списков']),
      stats.tables && plural(stats.tables, ['таблица', 'таблицы', 'таблиц']),
      stats.images && plural(stats.images, ['рисунок', 'рисунка', 'рисунков']),
      stats.footnotes && plural(stats.footnotes, ['сноска', 'сноски', 'сносок']),
    ].filter(Boolean);
  const page = result?.formatting.page;
  const headingLevels = result ? Object.keys(result.formatting.headings).length : 0;

  return (
    <form
      onSubmit={(event) => {
        event.preventDefault();
        void submit();
      }}
      noValidate
    >
      <PageHeader
        back={{ to: '/app', label: 'Мои файлы' }}
        eyebrow="Загрузка"
        title="Загрузка документа"
        description="Загрузите файл Word: текст, заголовки, списки, таблицы, рисунки и сноски станут блоками редактора. Файл разбирается в браузере — на сервер попадает только результат."
      />

      <div className={styles.layout}>
        <Panel title="Файл">
          <label
            className={dragging ? importStyles.dropActive : importStyles.drop}
            onDragOver={(event) => {
              event.preventDefault();
              setDragging(true);
            }}
            onDragLeave={() => setDragging(false)}
            onDrop={handleDrop}
          >
            <input
              type="file"
              accept=".docx,application/vnd.openxmlformats-officedocument.wordprocessingml.document"
              className={importStyles.fileInput}
              onChange={(event) => {
                void choose(event.target.files?.[0]);
                event.target.value = '';
              }}
              disabled={parsing || submitting}
            />
            <span className={importStyles.dropIcon} aria-hidden="true">
              {parsing ? (
                <Spinner size={22} label="Читаем файл" />
              ) : (
                <UploadIcon size={22} stroke="currentColor" />
              )}
            </span>
            <span className={importStyles.dropTitle}>
              {parsing
                ? 'Читаем файл…'
                : fileName
                  ? 'Выбрать другой файл'
                  : 'Перетащите файл .docx или выберите на компьютере'}
            </span>
            <span className={importStyles.dropHint}>
              Word 2007 и новее, до 30 МБ. Файлы .doc и .pdf не поддерживаются.
            </span>
          </label>

          {parseError && (
            <p className={styles.submitError} role="alert">
              {parseError}
            </p>
          )}

          {result && (
            <div className={importStyles.fileCard}>
              <span className={importStyles.fileIcon} aria-hidden="true">
                <DocumentIcon size={18} stroke="currentColor" />
              </span>
              <span className={importStyles.fileInfo}>
                <strong>{fileName}</strong>
                <span>{summary?.length ? summary.join(' · ') : 'Текст найден'}</span>
              </span>
            </div>
          )}
          {result && result.warnings.length > 0 && (
            <ul className={importStyles.warnings} aria-label="Что не перенесётся">
              {result.warnings.map((warning) => (
                <li key={warning}>{warning}</li>
              ))}
            </ul>
          )}

          {result && (
            <>
              <Field
                label="Название"
                counter={{ value: trimmedTitle.length, max: DOCUMENT_TITLE_MAX_LENGTH }}
                error={trimmedTitle ? null : 'Введите название работы.'}
              >
                {(id, describedBy) => (
                  <TextInput
                    id={id}
                    aria-describedby={describedBy}
                    value={title}
                    onChange={(event) => setTitle(event.target.value)}
                  />
                )}
              </Field>
              <Field label="Где хранить">
                {(id) => (
                  <Select
                    id={id}
                    value={space}
                    onChange={(event) => {
                      setSpace(event.target.value);
                      setStyleId(null);
                    }}
                  >
                    <option value={PERSONAL}>Личное пространство</option>
                    {(groups.data ?? []).map((group) => (
                      <option key={group.groupId} value={group.groupId}>
                        Группа «{group.groupName}»
                      </option>
                    ))}
                  </Select>
                )}
              </Field>
            </>
          )}
        </Panel>

        {result && (
          <Panel
            title="Оформление"
            description="Выберите, как оформить загруженный документ. Стиль можно сменить позже в редакторе."
          >
            <div className={styles.styles} role="radiogroup" aria-label="Оформление документа">
              <label
                className={effectiveMode === 'new' ? styles.styleActive : styles.style}
                aria-disabled={!canCreateGroupStyle || undefined}
              >
                <input
                  type="radio"
                  name="mode"
                  className={styles.radio}
                  checked={effectiveMode === 'new'}
                  disabled={!canCreateGroupStyle}
                  onChange={() => setMode('new')}
                />
                <span className={styles.radioMark} aria-hidden="true" />
                <span className={importStyles.choice}>
                  <span className={styles.styleName}>
                    <WandIcon size={16} stroke="currentColor" /> Создать стиль на основе документа
                  </span>
                  <span className={importStyles.choiceHint}>
                    {canCreateGroupStyle
                      ? 'Поля страницы, шрифт, интервалы, отступы и заголовки возьмём из файла.'
                      : 'Стили группы создают администратор и руководитель — выберите готовый стиль.'}
                  </span>
                </span>
              </label>

              {effectiveMode === 'new' && (
                <div className={importStyles.choiceBody}>
                  <Field label="Название стиля" counter={{ value: trimmedStyleName.length, max: 200 }}>
                    {(id) => (
                      <TextInput
                        id={id}
                        value={styleName}
                        maxLength={200}
                        onChange={(event) => setStyleName(event.target.value)}
                      />
                    )}
                  </Field>
                  <dl className={importStyles.detected}>
                    {page && (
                      <>
                        <dt>Страница</dt>
                        <dd>
                          {page.size}, {page.orientation === 'Landscape' ? 'альбомная' : 'книжная'}; поля:
                          левое {formatNumber(page.marginLeftMm)}, правое {formatNumber(page.marginRightMm)},
                          верхнее {formatNumber(page.marginTopMm)}, нижнее {formatNumber(page.marginBottomMm)}{' '}
                          мм
                        </dd>
                      </>
                    )}
                    <dt>Основной текст</dt>
                    <dd>
                      {describeParagraph(result.formatting.body) ??
                        'не определён — останется как в ГОСТ 7.32'}
                    </dd>
                    <dt>Заголовки</dt>
                    <dd>
                      {headingLevels
                        ? `найдено видов: ${headingLevels}`
                        : 'не найдены — останутся как в ГОСТ 7.32'}
                    </dd>
                  </dl>
                  <p className={importStyles.choiceHint}>
                    Остальные параметры (списки, таблицы, подписи, нумерация) возьмутся из системного стиля
                    ГОСТ 7.32. Новый стиль можно доработать в редакторе стилей.
                  </p>
                </div>
              )}

              <label className={effectiveMode === 'existing' ? styles.styleActive : styles.style}>
                <input
                  type="radio"
                  name="mode"
                  className={styles.radio}
                  checked={effectiveMode === 'existing'}
                  onChange={() => setMode('existing')}
                />
                <span className={styles.radioMark} aria-hidden="true" />
                <span className={importStyles.choice}>
                  <span className={styles.styleName}>Выбрать из доступных стилей</span>
                  <span className={importStyles.choiceHint}>
                    Оформление файла заменится выбранным стилем, текст и структура сохранятся.
                  </span>
                </span>
              </label>

              {effectiveMode === 'existing' && (
                <div className={importStyles.choiceBody}>
                  {styleList.error ? (
                    <p className={styles.styleError}>{errorMessage(styleList.error)}</p>
                  ) : null}
                  <div className={styles.styles} role="radiogroup" aria-label="Стиль оформления">
                    {availableStyles.map((style) => {
                      const checked = effectiveStyleId === style.id;
                      return (
                        <label key={style.id} className={checked ? styles.styleActive : styles.style}>
                          <input
                            type="radio"
                            name="style"
                            value={style.id}
                            checked={checked}
                            onChange={() => setStyleId(style.id)}
                            className={styles.radio}
                          />
                          <span className={styles.radioMark} aria-hidden="true" />
                          <span className={styles.styleName}>{style.name}</span>
                          {style.isSystem && <Badge tone="violet">Системный</Badge>}
                          {style.groupId && <Badge tone="blue">Группа</Badge>}
                          <Link
                            to={`/app/styles/${style.id}`}
                            className={styles.editStyle}
                            target="_blank"
                            aria-label={`Открыть стиль «${style.name}» в новой вкладке`}
                            title="Открыть в редакторе стиля"
                          >
                            <PenIcon size={16} stroke="currentColor" />
                          </Link>
                        </label>
                      );
                    })}
                  </div>
                </div>
              )}
            </div>
          </Panel>
        )}
      </div>

      <div className={styles.footer}>
        {submitError && (
          <p className={styles.submitError} role="alert">
            {submitError.message}{' '}
            {submitError.documentId && (
              <Link to={`/app/documents/${submitError.documentId}`}>Открыть документ</Link>
            )}
          </p>
        )}
        <AppButton to="/app" variant="ghost">
          Отмена
        </AppButton>
        <AppButton
          type="submit"
          variant="primary"
          loading={submitting}
          disabled={!canSubmit}
          icon={<UploadIcon size={16} stroke="currentColor" />}
        >
          Загрузить документ
        </AppButton>
      </div>
    </form>
  );
}
