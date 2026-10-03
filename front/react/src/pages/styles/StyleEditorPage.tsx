import { useState } from 'react';
import { useBlocker, useNavigate, useParams } from 'react-router';
import { AppButton } from '../../components/app/AppButton';
import { Badge } from '../../components/app/Badge';
import { ConfirmDialog } from '../../components/app/ConfirmDialog';
import { DemoNotice } from '../../components/app/DemoNotice';
import { Checkbox, Field, Select, TextInput } from '../../components/app/Field';
import { PageHeader } from '../../components/app/PageHeader';
import { EmptyState } from '../../components/app/StateViews';
import { useToast } from '../../components/app/toastContext';
import { CheckIcon, CopyIcon, TrashIcon } from '../../components/icons';
import { demoStyles } from '../../demo/demoStore';
import { elementCss } from '../../demo/styleCss';
import {
  ALIGNMENT_LABELS,
  FONT_FAMILIES,
  FONT_SIZES,
  LINE_SPACINGS,
  STYLE_ELEMENTS,
} from '../../demo/styleDefaults';
import { useDemoData } from '../../demo/useDemoData';
import type { Alignment, DemoStyle, ElementFormat, StyleElementKey } from '../../demo/types';
import styles from './StyleEditorPage.module.css';

type Tab = 'font' | 'paragraph' | 'numbering';

const TABS: { id: Tab; label: string }[] = [
  { id: 'font', label: 'Шрифт' },
  { id: 'paragraph', label: 'Абзац' },
  { id: 'numbering', label: 'Нумерация и разрывы' },
];

const NAME_MAX_LENGTH = 200;

export function StyleEditorPage() {
  const { styleId = '' } = useParams();
  useDemoData();
  const stored = demoStyles.get(styleId);

  if (!stored) {
    return (
      <EmptyState
        title="Стиль не найден"
        description="Возможно, он удалён или создан в другом браузере."
        action={<AppButton to="/app/styles">К списку стилей</AppButton>}
      />
    );
  }

  // key сбрасывает черновик при переходе к другому стилю.
  return <StyleEditor key={stored.id} stored={stored} />;
}

function StyleEditor({ stored }: { stored: DemoStyle }) {
  const navigate = useNavigate();
  const toast = useToast();
  const [draft, setDraft] = useState<DemoStyle>(() => structuredClone(stored));
  const [element, setElement] = useState<StyleElementKey>('heading-1');
  const [tab, setTab] = useState<Tab>('font');
  const [confirmDelete, setConfirmDelete] = useState(false);

  const readOnly = stored.isSystem;
  // Сравниваем только редактируемые поля: время изменения проставляет хранилище при сохранении.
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

  const save = () => {
    if (nameError) return;
    const name = draft.name.trim();
    demoStyles.save({ ...draft, name });
    setDraft((previous) => ({ ...previous, name }));
    toast.show('Стиль сохранён.');
  };

  const duplicate = () => {
    const copy = demoStyles.duplicate(stored.id);
    toast.show('Создана копия стиля.');
    navigate(`/app/styles/${copy.id}`);
  };

  return (
    <>
      <PageHeader
        back={{ to: '/app/styles', label: 'Все стили' }}
        eyebrow="Редактор стиля"
        title={draft.name || 'Без названия'}
        actions={
          <>
            <AppButton icon={<CopyIcon size={16} stroke="currentColor" />} onClick={duplicate}>
              Дублировать
            </AppButton>
            {!readOnly && (
              <AppButton
                variant="primary"
                icon={<CheckIcon size={16} stroke="#FFFFFF" strokeWidth={2.4} />}
                onClick={save}
                disabled={!dirty || Boolean(nameError)}
              >
                Сохранить стиль
              </AppButton>
            )}
          </>
        }
      />

      {readOnly ? (
        <div className={styles.readonly}>
          <Badge tone="violet">Системный</Badge>
          Профиль ГОСТ 7.32-2017 изменить нельзя. Нажмите «Дублировать», чтобы настроить свою копию.
        </div>
      ) : (
        <DemoNotice>API стилей в бэкенде пока нет: стиль хранится только в этом браузере.</DemoNotice>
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

          <fieldset className={styles.fields} disabled={readOnly}>
            {tab === 'font' && (
              <>
                <Field label="Шрифт">
                  {(id) => (
                    <Select
                      id={id}
                      value={format.fontFamily}
                      onChange={(event) => patch({ fontFamily: event.target.value })}
                    >
                      {FONT_FAMILIES.map((font) => (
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
                      {FONT_SIZES.map((size) => (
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
                        title={label}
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
                      {LINE_SPACINGS.map((value) => (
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
                  description="Номера заголовков, пунктов и источников формирует система, а не ручной текст."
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

      {!readOnly && (
        <div className={styles.dangerRow}>
          <AppButton
            variant="danger"
            icon={<TrashIcon size={16} stroke="currentColor" />}
            onClick={() => setConfirmDelete(true)}
          >
            Удалить стиль
          </AppButton>
        </div>
      )}

      {confirmDelete && (
        <ConfirmDialog
          title="Удалить стиль?"
          description="Документы с этим стилем вернутся к профилю ГОСТ 7.32-2017."
          confirmLabel="Удалить"
          tone="danger"
          onClose={() => setConfirmDelete(false)}
          onConfirm={async () => {
            demoStyles.remove(stored.id);
            toast.show('Стиль удалён.');
            navigate('/app/styles', { replace: true });
          }}
        />
      )}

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
