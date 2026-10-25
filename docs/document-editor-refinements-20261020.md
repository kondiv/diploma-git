# Уточнения редактора от 20.10.2026

Реализовано: независимый выбор стиля при создании по шаблону; вертикальные листы с прокруткой и переносом длинного абзаца; пустой абзац вместо автоматического «СОДЕРЖАНИЕ»; удаление подсказки об обновлении поля Word; редактируемые обозначения/номера подписей таблиц и рисунков с сохранением в DOCX.

Шаблон сохраняет свой стиль по умолчанию, а документ получает выбранный доступный стиль. Прежние проверки владельца и группы сохранены. Миграция SQL не нужна: captionPrefix хранится в нативном абзаце подписи DOCX, прежние файлы читаются без ручного префикса. Существующие документы не очищаются.

Допущения: содержание, явно включённое в выбранный шаблон или вставленное пользователем, остаётся; убрано только неявное создание в пустом документе. Ручное обозначение не перенумеровывает остальные объекты; для автоматического номера есть отдельная кнопка. Тарифные правила не добавлялись.

Проверки: dotnet restore; dotnet build --configuration Release (0 предупреждений); dotnet test --configuration Release --no-build (293 теста). Frontend build/lint прошли, test:documents — 12 тестов. Edge-стенд проверил 23 600 символов в одном абзаце на 11 вертикальных страницах, строки внутри полезной области, ввод/Backspace/Enter у границы страницы, сохранение жирных фрагментов, изменение обозначения таблицы, явный разрыв и пустой документ. Таблица из 70 строк заняла три листа, строка 50 успешно отредактирована. OpenXmlValidator и тесты повторного чтения проверили ручной префикс таблицы и рисунка, а также возврат к автоматической нумерации. Временные файлы браузерного стенда удалены после проверки.

Оставшиеся риски: совпадение пагинации с импортом Google Docs 1:1 не проверено; разные движки и шрифты могут давать разные переносы. Строка таблицы или изображение выше полезной области и точные правила висячих строк требуют отдельной проверки экранной проекции.

Локальные контейнеры `diplomagit` и `frontend` пересобраны и запущены через Docker Compose. Проверены HTTP 200 фронтенда `/healthz` и API `/openapi/v1.json`; в OpenAPI присутствует новое поле captionPrefix. Новых зависимостей и миграций нет.

Изменённые файлы этого уточнения:

- `DiplomaGit/DiplomaGit.Application/Contracts/Documents/Models/DocumentBlock.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/DocumentContentFactory.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/DocumentErrors.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/DocumentService.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/Validation/UpdateDocumentRequestValidator.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Document.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/WordDocumentFormatting.Captions.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/WordDocumentFormatting.Objects.cs`
- `DiplomaGit/DiplomaGit.UnitTests/Application/Documents/DocumentServiceTests.cs`
- `DiplomaGit/DiplomaGit.UnitTests/Infrastructure/Documents/DocumentObjectsTests.cs`
- `DiplomaGit/DiplomaGit.UnitTests/Infrastructure/Documents/OfficeImoDocumentContentCodecTests.cs`
- `front/react/src/api/models/documents.ts`
- `front/react/src/documents/objectCaptions.ts`
- `front/react/src/pages/documents/CreateDocumentPage.tsx`
- `front/react/src/pages/editor/DocumentObject.tsx`
- `front/react/src/pages/editor/PagedDocument.tsx`
- `front/react/src/pages/editor/PagedDocument.module.css`
- `front/react/src/pages/editor/paginateEditor.ts`
- `front/react/tests/document-formatting.test.ts`
- `docs/product-requirements.md`
- `docs/document-templates.md`
- `docs/document-formatting.md`
- `docs/document-versioning.md`
- `docs/document-editor-changes-20261020.md`
- `docs/document-editor-refinements-20261020.md`
