# Проверка импорта ВКР — 13.11.2026

Исходник: ВКР_ХлынинР_29_05.docx. Исходный файл не изменялся.

## Результат

- Структурные заголовки и обозначения приложений распознаются отдельно; центр не учитывает красную строку.
- Импортированное оглавление использует исходное оформление строк, начинается под заголовком и продолжает поток на следующем листе.
- Разрыв страницы не рисует чёрную горизонтальную линию.
- Таблицы используют остаток листа. Продолжения получают подпись с номером и исходным оформлением, включая высокие строки.
- Новые рисунки и таблицы добавляются в исходный пакет. Повторное сохранение неизменённого рисунка не дублирует его media-часть.
- В интерфейсе доступны все типы абзацев, уровни заголовков 1–9, размеры листа A4/A3, контрольные пункты, уровни списков, выбор источников и альтернативное описание изображения.

## Проверки

- .NET: restore, Release build, 452 теста — успешно; сборка без предупреждений.
- Frontend: production build и 17 тестов — успешно. Lint: ошибок нет, три существующих предупреждения в discussion-state.browser.tsx.
- Docker: окончательные сервер и frontend собраны и запущены; из-за временного EOF Registry использованы те же базовые образы с закешированными digest без изменения исходных Dockerfile.
- Через интерфейс BranchEd: импорт, вставка рисунка с подписью, повторное открытие, изменение описания рисунка, скачивание DOCX.
- Скачанный итоговый DOCX повторно прочитан и сохранён серверным кодеком: 508 блоков, 38 редактируемых таблиц и добавленный рисунок; количество блоков после повторного сохранения не изменилось.
- В Google Docs открыты исходник и скачанные DOCX. Проверены начало оглавления под заголовком, центр заголовков и оформление подписей продолжений.

Общее количество страниц у собственного пагинатора и Google Docs может различаться. Сложные исходные объекты сохраняют серверные ограничения редактирования.

## Изменённые файлы

- `DiplomaGit/DiplomaGit.Application/Contracts/Documents/Models/DocumentBlockLayout.cs`
- `DiplomaGit/DiplomaGit.Application/Contracts/Documents/Models/DocumentContentsEntryLayout.cs`
- `DiplomaGit/DiplomaGit.Application/Contracts/Documents/Models/DocumentTableContinuationLayout.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/DocumentEditEngine.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/DocumentEditorProjection.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocx.Editing.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocx.Images.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocx.Native.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocx.Reading.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocxPackage.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/ServerDocumentPaginator.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/WordDocumentFormatting.ImportedObjects.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/WordDocumentFormatting.KeepRelated.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/WordDocumentFormatting.Pagination.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/WordDocumentFormatting.Reading.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/WordDocumentFormatting.TableContinuations.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/WordDocumentFormatting.cs`
- `DiplomaGit/DiplomaGit.UnitTests/Application/Documents/DocumentEditEngineTests.cs`
- `DiplomaGit/DiplomaGit.UnitTests/Infrastructure/Documents/DocxImportTests.cs`
- `DiplomaGit/DiplomaGit.UnitTests/Infrastructure/Documents/ServerDocumentPaginatorTests.cs`
- `docs/docx-import.md`
- `docs/server-document-editor.md`
- `docs/server-document-pagination.md`
- `front/react/src/api/models/documents.ts`
- `front/react/src/pages/editor/DocumentToolbar.tsx`
- `front/react/src/pages/editor/ServerDocumentEditor.tsx`
