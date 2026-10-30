# Фронтенд main в load-document

28.10.2026 по запросу пользователя каталог front/ в load-document приведён к снимку main на коммите 5aa050ec4bef935e79c0166433348367c3d731a6.

Проверка: 231 исходный файл; хеши всех файлов совпадают со снимком; дополнительных неигнорируемых исходных файлов нет. Игнорируемые зависимости, локальные настройки и результаты сборки не являются частью снимка Git.

Перенесено поведение main целиком, включая браузерную пагинацию и интерфейс без загрузки DOCX. Серверные API импорта и расчёта страниц остаются в ветке, но этот фронтенд их не использует. Прежние описания серверной раскладки относятся к серверному коду и предыдущему интерфейсу, а не к перенесённому фронтенду.

Backend, gateway и конфигурация контейнеров не изменялись. Ветка main и история Git не изменялись. Файлы не закоммичены.

Снимок main, перечень blob-хешей и архив фронтенда load-document до переноса: C:/Users/shind/Documents/Codex/main-frontend-20261028-5aa050ec/.

Изменённые файлы фронтенда (относительно load-document до переноса):

```text
M	front/react/README.md
D	front/react/src/api/models/documentLayout.ts
D	front/react/src/documents/changeBlockType.ts
M	front/react/src/documents/contentMapping.ts
D	front/react/src/documents/layoutContent.ts
M	front/react/src/documents/pageLayout.ts
M	front/react/src/documents/styleMapping.ts
M	front/react/src/pages/documents/CreateDocumentPage.tsx
D	front/react/src/pages/documents/ImportDocumentPanel.tsx
M	front/react/src/pages/editor/BlockEditor.tsx
M	front/react/src/pages/editor/DocumentImageEditor.tsx
M	front/react/src/pages/editor/DocumentObject.tsx
M	front/react/src/pages/editor/DocumentObjectCaption.tsx
M	front/react/src/pages/editor/DocumentTableEditor.tsx
D	front/react/src/pages/editor/EditableTableCell.tsx
D	front/react/src/pages/editor/ImportedDocumentContents.tsx
D	front/react/src/pages/editor/ImportedImageCaption.tsx
M	front/react/src/pages/editor/inlineFormatting.ts
M	front/react/src/pages/editor/numbering.ts
D	front/react/src/pages/editor/serverLayoutDom.ts
D	front/react/src/pages/editor/useServerDocumentLayout.ts
M	front/react/src/pages/home/HomePage.tsx
M	front/react/tests/document-formatting.test.ts
A	front/react/src/pages/editor/paginateEditor.ts
```

Проверки после переноса: npm run lint, npm run build и npm run test:documents завершились успешно; 20 тестов прошли. Проверка хешей исходных файлов подтверждает точное соответствие сохранённому main.
