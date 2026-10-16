import { useState } from 'react';
import { useBlocker, useNavigate, useParams } from 'react-router';
import { ApiError, errorMessage } from '../../api/client';
import { stylesApi, type DocumentStyle } from '../../api/documents';
import { usersApi } from '../../api/users';
import { useApiQuery } from '../../api/useApiQuery';
import { useCurrentUser } from '../../auth/currentUserContext';
import { AppButton } from '../../components/app/AppButton';
import { Badge } from '../../components/app/Badge';
import { ConfirmDialog } from '../../components/app/ConfirmDialog';
import { Checkbox, Field, Select, TextInput } from '../../components/app/Field';
import { PageHeader } from '../../components/app/PageHeader';
import { EmptyState, ErrorState, LoadingState } from '../../components/app/StateViews';
import { useToast } from '../../components/app/toastContext';
import { CheckIcon, CopyIcon } from '../../components/icons';
import { elementCss } from '../../demo/styleCss';
import {
  ALIGNMENT_LABELS,
  FONT_FAMILIES,
  FONT_SIZES,
  LINE_SPACINGS,
  STYLE_ELEMENTS,
} from '../../demo/styleDefaults';
import type { Alignment, DemoStyle, ElementFormat, StyleElementKey } from '../../demo/types';
import { definitionFromEditor, SERVER_STYLE_ELEMENTS, styleFromServer } from '../../documents/serverModel';
import styles from './StyleEditorPage.module.css';

const SERVER_PENDING_HINT = 'Сервер пока не хранит этот параметр — появится с полной моделью стиля (DOC-5 #60).';

type Tab = 'font' | 'paragraph' | 'numbering';

const TABS: { id: Tab; label: string }[] = [
  { id: 'font', label: 'Шрифт' },
  { id: 'paragraph', label: 'Абзац' },
  { id: 'numbering', label: 'Нумерация и разрывы' },
];

const NAME_MAX_LENGTH = 200;

export function StyleEditorPage() {
  const { styleId = '' } = useParams();
  const { user } = useCurrentUser();
  // Отдельного GET стиля в API нет: берём его из списка доступных пользователю стилей.
  const query = useApiQuery(
    async (signal) => {
      const list = await stylesApi.list(signal);
      const memberships = await usersApi.getGroups(user.id, signal);
      return { style: list.find((item) => item.id === styleId) ?? null, memberships };
    },
    [styleId, user.id],
  );

  if (query.error) {
    return <ErrorState error={query.error} title="Не удалось загрузить стиль" onRetry={query.reload} />;
  }
  if (!query.data) return <LoadingState label="Загружаем стиль…" />;

  const { style, memberships } = query.data;
  if (!style) {
    return (
      <EmptyState
        title="Стиль не найден"
        description="Стиль удалён или недоступен вам."
        action={<AppButton to="/app/styles">К списку стилей</AppButton>}
      />
    );
  }

  // Личный стиль изменяет его автор, групповой — администратор группы и Manager; окончательно решает сервер.
  const membership = memberships.find((item) => item.groupId === style.groupId);
  const canEdit =
    !style.isSystem &&
    (style.groupId
      ? Boolean(membership && (membership.isAdmin || membership.role === 'Manager'))
      : style.createdByUserId === user.id);

  // key сбрасывает черновик при переходе к другому стилю.
  return (
    <StyleEditor
      key={style.id}
      stored={style}
      canEdit={canEdit}
      onSaved={(saved) =>
        query.setData((previous) => ({ memberships: previous?.memberships ?? [], style: saved }))
      }
    />
  );
}

interface StyleEditorProps {
  stored: DocumentStyle;
  canEdit: boolean;
  onSaved: (style: DocumentStyle) => void;
}

function StyleEditor({ stored: storedStyle, canEdit, onSaved }: StyleEditorProps) {
  const navigate = useNavigate();
  const toast = useToast();
  const stored = styleFromServer(storedStyle);
  const [draft, setDraft] = useState<DemoStyle>(() => structuredClone(stored));
  const [element, setElement] = useState<StyleElementKey>('heading-1');
  const [tab, setTab] = useState<Tab>('font');
  const [saving, setSaving] = useState(false);
  const [forbidden, setForbidden] = useState(false);

  const readOnly = !canEdit || forbidden;
  const elementSupported = SERVER_STYLE_ELEMENTS.has(element);
  // Сравниваем только редактируемые поля.
  const dirty =
    !readOnly &&
    (draft.name !== stored.name || JSON.stringify(draft.elements) !== JSON.stringify(stored.elements));
  const format = draft.elements[element];
  const nameError = !draft.name.trim() ? 'Введите название стиля.' : null;

  // Не даём уйти со страницы с несохранёнными правками без предупреждения.
  const blocker = useBlocker(
    ({ currentLocation, nextLocation }) => dirty && currentLocation.pathname !== nextLocation.pathname,
  );

  const patch = (change: Partial<ElementFormat>) =>
    setDraft((previous) => ({
      ...previous,
      elements: { ...previous.elements, [element]: { ...previous.elements[element], ...change } },
    }));

  const save = async () => {
    if (nameError) return;
    const name = draft.name.trim();
    setSaving(true);
    try {
      // Параметры, которых нет в редакторе, и поля страницы сохраняются из исходного серверного стиля.
      const saved = await stylesApi.update(
        storedStyle.id,
        name,
        definitionFromEditor(draft.elements, storedStyle.definition),
      );
      onSaved(saved);
      setDraft(styleFromServer(saved));
      toast.show('Стиль сохранён.');
    } catch (reason) {
      if (reason instanceof ApiError && reason.status === 403) setForbidden(true);
      toast.show(errorMessage(reason), 'error');
    } finally {
      setSaving(false);
    }
  };

  /** Копия — всегда личный стиль текущего пользователя. */
  const duplicate = async () => {
    try {
      const copy = await stylesApi.create(
        `${draft.name.trim() || stored.name} (копия)`,
        definitionFromEditor(draft.elements, storedStyle.definition),
      );
      toast.show('Создана личная копия стиля.');
      navigate(`/app/styles/${copy.id}`);
    } catch (reason) {
      toast.show(errorMessage(reason), 'error');
    }
  };

  return (
    <>
      <PageHeader
        back={{ to: '/app/styles', label: 'Все стили' }}
        eyebrow="Редактор стиля"
        title={draft.name || 'Без названия'}
        actions={
          <>
            <AppButton icon={<CopyIcon size={16} stroke="currentColor" />} onClick={() => void duplicate()}>
              Дублировать
            </AppButton>
            {!readOnly && (
              <AppButton
                variant="primary"
                icon={<CheckIcon size={16} stroke="#FFFFFF" strokeWidth={2.4} />}
                onClick={() => void save()}
                loading={saving}
                disabled={!dirty || Boolean(nameError)}
              >
                Сохранить стиль
              </AppButton>
            )}
          </>
        }
      />

      {storedStyle.isSystem ? (
        <div className={styles.readonly}>
          <Badge tone="violet">Системный</Badge>
          Профиль ГОСТ 7.32-2017 изменить нельзя. Нажмите «Дублировать», чтобы настроить свою копию.
        </div>
      ) : readOnly ? (
        <div className={styles.readonly}>
          <Badge tone={storedStyle.groupId ? 'blue' : 'neutral'}>
            {storedStyle.groupId ? 'Групповой' : 'Личный'}
          </Badge>
          {storedStyle.groupId
            ? 'Групповой стиль изменяют администратор и руководитель группы. Можно создать личную копию.'
            : 'Этот стиль принадлежит другому пользователю. Можно создать личную копию.'}
        </div>
      ) : (
        <div className={styles.readonly}>
          Сервер хранит поля страницы, обычный текст и заголовки 1–2 уровня. Остальные элементы и параметры
          появятся с полной моделью стиля (DOC-5 #60); предпросмотр приблизителен.
        </div>
      )}

      <div className={styles.editor}>
        <aside className={styles.elements}>
          <span className={styles.asideTitle}>Элементы разметки</span>
          <ul>
            {STYLE_ELEMENTS.map((item) => (
              <li key={item.key}>
                <button
                  type="button"
                  className={item.key === element ? styles.elementActive : styles.element}
                  onClick={() => setElement(item.key)}
                  aria-current={item.key === element || undefined}
                  title={SERVER_STYLE_ELEMENTS.has(item.key) ? undefined : SERVER_PENDING_HINT}
                  data-unsupported={!SERVER_STYLE_ELEMENTS.has(item.key) || undefined}
                >
                  <span className={styles.elementLabel}>{item.label}</span>
                  <span className={styles.elementDescription}>{item.description}</span>
                </button>
              </li>
            ))}
          </ul>
        </aside>

        <section className={styles.properties}>
          {!readOnly && (
            <Field label="Название стиля" error={nameError}>
              {(id) => (
                <TextInput
                  id={id}
                  value={draft.name}
                  maxLength={NAME_MAX_LENGTH}
                  onChange={(event) => setDraft((previous) => ({ ...previous, name: event.target.value }))}
                />
              )}
            </Field>
          )}

          <div className={styles.tabs} role="tablist">
            {TABS.map((item) => (
              <button
                key={item.id}
                type="button"
                role="tab"
                aria-selected={tab === item.id}
                className={tab === item.id ? styles.tabActive : styles.tab}
                onClick={() => setTab(item.id)}
              >
                {item.label}
              </button>
            ))}
          </div>

          {!elementSupported && <p className={styles.pendingHint}>{SERVER_PENDING_HINT}</p>}
          <fieldset className={styles.fields} disabled={readOnly || !elementSupported}>
            {tab === 'font' && (
              <>
                <Field label="Шрифт">
                  {(id) => (
                    <Select
                      id={id}
                      value={format.fontFamily}
                      onChange={(event) => patch({ fontFamily: event.target.value })}
                    >
                      {withCurrent(FONT_FAMILIES, format.fontFamily).map((font) => (
                        <option key={font}>{font}</option>
                      ))}
                    </Select>
                  )}
                </Field>
                <Field label="Кегль, пт">
                  {(id) => (
                    <Select
                      id={id}
                      value={format.fontSize}
                      onChange={(event) => patch({ fontSize: Number(event.target.value) })}
                    >
                      {withCurrent(FONT_SIZES, format.fontSize).map((size) => (
                        <option key={size} value={size}>
                          {size}
                        </option>
                      ))}
                    </Select>
                  )}
                </Field>
                <div className={styles.toggleGroup} role="group" aria-label="Начертание">
                  <span className={styles.groupLabel}>Начертание</span>
                  <div className={styles.toggles}>
                    {(
                      [
                        ['bold', 'Ж', 'Полужирный'],
                        ['italic', 'К', 'Курсив'],
                        ['underline', 'Ч', 'Подчёркнутый'],
                        ['uppercase', 'АА', 'Прописные'],
                      ] as const
                    ).map(([key, glyph, label]) => (
                      <button
                        key={key}
                        type="button"
                        className={format[key] ? styles.toggleOn : styles.toggle}
                        onClick={() => patch({ [key]: !format[key] })}
                        aria-pressed={format[key]}
                        // Регистр в серверном DOCX пока не задаётся.
                        disabled={key === 'uppercase'}
                        title={key === 'uppercase' ? SERVER_PENDING_HINT : label}
                        data-glyph={key}
                      >
                        {glyph}
                      </button>
                    ))}
                  </div>
                </div>
              </>
            )}

            {tab === 'paragraph' && (
              <>
                <Field label="Выравнивание">
                  {(id) => (
                    <Select
                      id={id}
                      value={format.alignment}
                      onChange={(event) => patch({ alignment: event.target.value as Alignment })}
                    >
                      {Object.entries(ALIGNMENT_LABELS).map(([value, label]) => (
                        <option key={value} value={value}>
                          {label}
                        </option>
                      ))}
                    </Select>
                  )}
                </Field>
                <Field label="Межстрочный интервал">
                  {(id) => (
                    <Select
                      id={id}
                      value={format.lineSpacing}
                      onChange={(event) => patch({ lineSpacing: Number(event.target.value) })}
                    >
                      {withCurrent(LINE_SPACINGS, format.lineSpacing).map((value) => (
                        <option key={value} value={value}>
                          {value.toLocaleString('ru-RU')}
                        </option>
                      ))}
                    </Select>
                  )}
                </Field>
                <NumberField
                  label="Отступ перед, пт"
                  value={format.spaceBefore}
                  max={72}
                  onChange={(spaceBefore) => patch({ spaceBefore })}
                />
                <NumberField
                  label="Отступ после, пт"
                  value={format.spaceAfter}
                  max={72}
                  onChange={(spaceAfter) => patch({ spaceAfter })}
                />
                <NumberField
                  label="Отступ слева, мм"
                  value={format.indentLeft}
                  max={60}
                  step={0.5}
                  onChange={(indentLeft) => patch({ indentLeft })}
                />
                <NumberField
                  label="Первая строка, мм"
                  value={format.firstLineIndent}
                  max={40}
                  step={0.5}
                  onChange={(firstLineIndent) => patch({ firstLineIndent })}
                />
              </>
            )}

            {tab === 'numbering' && (
              <div className={styles.checks}>
                <Checkbox
                  checked={format.autoNumber}
                  onChange={(event) => patch({ autoNumber: event.target.checked })}
                  label="Нумеровать автоматически"
                  description={`Номера формирует система, а не ручной текст. ${SERVER_PENDING_HINT}`}
                  disabled
                />
                <Checkbox
                  checked={format.pageBreakBefore}
                  onChange={(event) => patch({ pageBreakBefore: event.target.checked })}
                  label="Начинать с новой страницы"
                  description="Разрыв страницы перед элементом — для разделов основной части."
                />
              </div>
            )}
          </fieldset>
        </section>
      </div>

      <section className={styles.previewSection}>
        <span className={styles.asideTitle}>Пример страницы</span>
        <div className={styles.previewScroll}>
          <StylePreview style={draft} highlighted={element} />
        </div>
      </section>

      {/* Безопасное удаление, импорт и экспорт стиля — DOC-13 #106: до него кнопки удаления нет. */}

      {blocker.state === 'blocked' && (
        <ConfirmDialog
          title="Уйти без сохранения?"
          description="Изменения стиля будут потеряны."
          confirmLabel="Уйти"
          tone="danger"
          onClose={() => blocker.reset()}
          onConfirm={async () => blocker.proceed()}
        />
      )}
    </>
  );
}

/** Значение с сервера может отсутствовать в типовом списке — добавляем его, чтобы не подменить молча. */
function withCurrent<T extends string | number>(options: readonly T[], current: T): T[] {
  return options.includes(current) ? [...options] : [...options, current];
}

interface NumberFieldProps {
  label: string;
  value: number;
  max: number;
  step?: number;
  onChange: (value: number) => void;
}

function NumberField({ label, value, max, step = 1, onChange }: NumberFieldProps) {
  return (
    <Field label={label}>
      {(id) => (
        <TextInput
          id={id}
          type="number"
          min={0}
          max={max}
          step={step}
          value={value}
          onChange={(event) => {
            const next = Number(event.target.value);
            if (Number.isFinite(next)) onChange(Math.min(Math.max(next, 0), max));
          }}
        />
      )}
    </Field>
  );
}

/** Мини-страница с образцами всех элементов; выбранный элемент подсвечен. */
function StylePreview({ style, highlighted }: { style: DemoStyle; highlighted: StyleElementKey }) {
  const css = (key: StyleElementKey) => elementCss(style.elements[key]);
  const mark = (key: StyleElementKey) => (key === highlighted ? styles.highlighted : undefined);
  const number = (key: StyleElementKey, value: string) => (style.elements[key].autoNumber ? `${value} ` : '');

  return (
    <div className={styles.page}>
      <h4 className={mark('heading-1')} style={css('heading-1')}>
        {number('heading-1', '1')}Анализ предметной области
      </h4>
      <p className={mark('body')} style={css('body')}>
        Развитие беспилотных авиационных систем за последние десять лет привело к появлению новых классов
        задач в области навигации и связи.
      </p>
      <h5 className={mark('heading-2')} style={css('heading-2')}>
        {number('heading-2', '1.1')}Постановка задачи
      </h5>
      <p className={mark('numbered-list')} style={css('numbered-list')}>
        {number('numbered-list', '1)')}анализ существующих решений;
      </p>
      <p className={mark('numbered-list')} style={css('numbered-list')}>
        {number('numbered-list', '2)')}разработка алгоритма маршрутизации.
      </p>
      <h6 className={mark('heading-3')} style={css('heading-3')}>
        {number('heading-3', '1.1.1')}Критерии оценки
      </h6>
      <p className={mark('unordered-list')} style={css('unordered-list')}>
        • точность навигации;
      </p>
      <div className={styles.figure} aria-hidden="true" />
      <p className={mark('figure-caption')} style={css('figure-caption')}>
        Рисунок 1 — Схема маршрута
      </p>
      <h4 className={mark('heading-1')} style={{ ...css('heading-1'), marginTop: '18pt' }}>
        Список использованных источников
      </h4>
      <p className={mark('bibliography-item')} style={css('bibliography-item')}>
        {number('bibliography-item', '1.')}ГОСТ 7.32-2017. Отчёт о научно-исследовательской работе.
      </p>
    </div>
  );
}
