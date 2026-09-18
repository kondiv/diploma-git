# DiplomaGit — фронтенд

React-приложение DiplomaGit (бренд на лендинге — BranchEd). Сейчас содержит только лендинг, перенесённый из HTML-макета `front/landing/Main.dc.html`; остальные экраны будут добавляться сюда же.

## Стек

- Vite 8, React 19, TypeScript;
- CSS Modules + дизайн-токены в `src/styles/tokens.css`;
- oxlint (конфигурация шаблона Vite), Prettier (`.prettierrc`, запускается через `npx prettier`).

Дополнительные зависимости (роутер, UI-библиотеки, state-менеджер) пока не добавлялись — для одной страницы они не нужны.

## Запуск

```powershell
cd front/react
npm install
npm run dev
```

Проверки:

```powershell
npm run lint
npm run build
```

`npm run build` выполняет `tsc -b` и сборку Vite в `dist/`.

## Структура

```text
src/
  main.tsx                 точка входа, подключает глобальные стили
  App.tsx                  корневой компонент (пока рендерит только лендинг)
  styles/
    tokens.css             цвета, шрифты, радиусы, тени
    global.css             reset, базовая типографика, утилиты .grad-bg/.grad-text/.dot-*
  components/
    icons/                 SVG-иконки и SvgDefs (градиент #bGrad и фильтр #softGlow)
    ui/                    переиспользуемые примитивы: Button, Container, Pill, SectionHeading, CheckList, Logo, Reveal…
  pages/
    landing/
      LandingPage.tsx      сборка секций
      content.ts           все тексты лендинга
      sections/            Header, Hero, Audience, HowItWorks, Branches, Features, Comparison, Faq, FinalCta, Footer
```

`SvgDefs` рендерится один раз в `LandingPage`; иконки с градиентной обводкой ссылаются на `url(#bGrad)` и без него не отрисуются.

## Анимации

Все анимации — на CSS, без библиотек:

- `Reveal` (`components/ui/Reveal.tsx`) через IntersectionObserver плавно показывает блок при первом попадании в viewport и вешает глобальный класс `is-in-view`; дочерние анимации в CSS Modules запускаются селектором `.wrapper:global(.is-in-view) .child` (граф веток, галочки пайплайна, пункты сравнения);
- hover-эффекты кнопок, ссылок, карточек и тегов лежат рядом с их стилями;
- общие keyframes (`float`, `glow-drift`, `pulse-ring`, `shimmer`) — в `styles/global.css`;
- при `prefers-reduced-motion: reduce` анимации и переходы отключаются глобально.

## Отличия от HTML-макета

- Inline-стили заменены на CSS Modules и токены; визуально страница соответствует макету на ширине 1440px.
- Добавлены брейкпоинты для планшетов и телефонов (в макете адаптива не было).
- FAQ — аккордеон с первым открытым вопросом (в макете все ответы были раскрыты).
- Шрифты Manrope и Space Grotesk подключаются из Google Fonts в `index.html`.
