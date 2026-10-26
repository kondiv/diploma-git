# Рефакторинг файлов документов от 26.10.2026

Область: последние изменения документов, импорта и экспорта DOCX, оформления и редактора. Файлы групп, авторизация, схема БД и зависимости проекта не изменялись в рамках этого рефакторинга.

## Изменения

- В начале затронутых файлов кода добавлено краткое описание назначения на русском языке.
- Развёрнуты однострочные блоки обработки ошибок, выражения и JSX; сохранены существующие соглашения C# и настройки Prettier фронтенда.
- Подготовка имени документа и стиля вынесена в именованные методы сценария импорта.
- Чтение блоков, таблиц, ссылок и фрагментов текста разделено на небольшие операции.
- Отдельно выделены проверка ограничений пакета, поиск основной части DOCX и проверка её типа.
- Извлечение семантических стилей и проверка снимка оформления разбиты на последовательные шаги.
- Обработчики загрузки DOCX и навигации по оглавлению отделены от JSX.

## Допущения и границы

Рефакторинг сохраняет существующие API, правила доступа, форматы JSON и DOCX. Область выбрана по изменённым и новым файлам документов в рабочем дереве, а не по всем историческим файлам репозитория. Новая функциональность не добавлялась. Проверки не доказывают совпадение разбиения страниц с Google Docs; отдельный визуальный прогон для изменения читаемости кода не проводился.

## Файлы кода

Проверено: `dotnet restore --disable-parallel -m:1`, `dotnet build --configuration Release --no-restore -m:1` (0 предупреждений и ошибок), `dotnet test --configuration Release --no-build -m:1` (325 тестов), `npm run lint`, `npm run build`, `npm run test:documents` (23 теста), `git diff --check`. Фронтенд собирался и тестировался вне ограничений песочницы из-за `spawn EPERM`; сборка сообщает предупреждение Vite о размере основного чанка более 500 кБ.

- [DiplomaGit/DiplomaGit.Application/Contracts/Documents/Models/DocumentBlock.cs](../DiplomaGit/DiplomaGit.Application/Contracts/Documents/Models/DocumentBlock.cs)
- [DiplomaGit/DiplomaGit.Application/Contracts/Documents/Models/DocumentContent.cs](../DiplomaGit/DiplomaGit.Application/Contracts/Documents/Models/DocumentContent.cs)
- [DiplomaGit/DiplomaGit.Application/Contracts/Documents/Models/DocumentTable.cs](../DiplomaGit/DiplomaGit.Application/Contracts/Documents/Models/DocumentTable.cs)
- [DiplomaGit/DiplomaGit.Application/Contracts/Documents/Models/DocumentTextRun.cs](../DiplomaGit/DiplomaGit.Application/Contracts/Documents/Models/DocumentTextRun.cs)
- [DiplomaGit/DiplomaGit.Application/Contracts/Documents/Models/ImportedContentsEntry.cs](../DiplomaGit/DiplomaGit.Application/Contracts/Documents/Models/ImportedContentsEntry.cs)
- [DiplomaGit/DiplomaGit.Application/Contracts/Documents/Models/ImportedParagraphPreview.cs](../DiplomaGit/DiplomaGit.Application/Contracts/Documents/Models/ImportedParagraphPreview.cs)
- [DiplomaGit/DiplomaGit.Application/Documents/DocumentErrors.cs](../DiplomaGit/DiplomaGit.Application/Documents/DocumentErrors.cs)
- [DiplomaGit/DiplomaGit.Application/Documents/DocumentImportLimits.cs](../DiplomaGit/DiplomaGit.Application/Documents/DocumentImportLimits.cs)
- [DiplomaGit/DiplomaGit.Application/Documents/DocumentService.Editing.cs](../DiplomaGit/DiplomaGit.Application/Documents/DocumentService.Editing.cs)
- [DiplomaGit/DiplomaGit.Application/Documents/DocumentService.Import.cs](../DiplomaGit/DiplomaGit.Application/Documents/DocumentService.Import.cs)
- [DiplomaGit/DiplomaGit.Application/Documents/IDocumentContentCodec.cs](../DiplomaGit/DiplomaGit.Application/Documents/IDocumentContentCodec.cs)
- [DiplomaGit/DiplomaGit.Application/Documents/IDocumentService.cs](../DiplomaGit/DiplomaGit.Application/Documents/IDocumentService.cs)
- [DiplomaGit/DiplomaGit.Application/Documents/ImportedDocument.cs](../DiplomaGit/DiplomaGit.Application/Documents/ImportedDocument.cs)
- [DiplomaGit/DiplomaGit.Application/Documents/Validation/DocumentObjectValidation.cs](../DiplomaGit/DiplomaGit.Application/Documents/Validation/DocumentObjectValidation.cs)
- [DiplomaGit/DiplomaGit.Application/Documents/Validation/UpdateDocumentRequestValidator.cs](../DiplomaGit/DiplomaGit.Application/Documents/Validation/UpdateDocumentRequestValidator.cs)
- [DiplomaGit/DiplomaGit.Domain/Documents/Definitions/PageLayoutDefinition.cs](../DiplomaGit/DiplomaGit.Domain/Documents/Definitions/PageLayoutDefinition.cs)
- [DiplomaGit/DiplomaGit.Domain/Documents/DocumentDefinitionValidator.Layout.cs](../DiplomaGit/DiplomaGit.Domain/Documents/DocumentDefinitionValidator.Layout.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocx.Contents.cs](../DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocx.Contents.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocx.Editing.cs](../DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocx.Editing.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocx.Images.cs](../DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocx.Images.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocx.Native.cs](../DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocx.Native.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocx.Pagination.cs](../DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocx.Pagination.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocx.Reading.cs](../DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocx.Reading.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocx.StyleProfile.cs](../DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocx.StyleProfile.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocxNamespaces.cs](../DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocxNamespaces.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocxNumbering.cs](../DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocxNumbering.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocxPackage.cs](../DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocxPackage.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocxStyles.cs](../DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocxStyles.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Documents/NativeDocumentProfile.cs](../DiplomaGit/DiplomaGit.Infrastructure/Documents/NativeDocumentProfile.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Documents/OfficeImoDocumentContentCodec.cs](../DiplomaGit/DiplomaGit.Infrastructure/Documents/OfficeImoDocumentContentCodec.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Documents/WordDocumentFormatting.cs](../DiplomaGit/DiplomaGit.Infrastructure/Documents/WordDocumentFormatting.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Documents/WordDocumentFormatting.Import.cs](../DiplomaGit/DiplomaGit.Infrastructure/Documents/WordDocumentFormatting.Import.cs)
- [DiplomaGit/DiplomaGit.Infrastructure/Documents/WordDocumentFormatting.Layout.cs](../DiplomaGit/DiplomaGit.Infrastructure/Documents/WordDocumentFormatting.Layout.cs)
- [DiplomaGit/DiplomaGit.UnitTests/Application/Documents/DocumentServiceTests.cs](../DiplomaGit/DiplomaGit.UnitTests/Application/Documents/DocumentServiceTests.cs)
- [DiplomaGit/DiplomaGit.UnitTests/Infrastructure/Documents/DocxImportTests.cs](../DiplomaGit/DiplomaGit.UnitTests/Infrastructure/Documents/DocxImportTests.cs)
- [DiplomaGit/DiplomaGit.UnitTests/Infrastructure/Documents/ExternalDocxFixture.cs](../DiplomaGit/DiplomaGit.UnitTests/Infrastructure/Documents/ExternalDocxFixture.cs)
- [DiplomaGit/DiplomaGit.UnitTests/Infrastructure/Documents/NativeDocxReimportTests.cs](../DiplomaGit/DiplomaGit.UnitTests/Infrastructure/Documents/NativeDocxReimportTests.cs)
- [DiplomaGit/DiplomaGit.UnitTests/OpenApi/EnumSchemaTests.cs](../DiplomaGit/DiplomaGit.UnitTests/OpenApi/EnumSchemaTests.cs)
- [DiplomaGit/DiplomaGit/Controllers/DocumentsController.cs](../DiplomaGit/DiplomaGit/Controllers/DocumentsController.cs)
- [front/react/src/api/documents.ts](../front/react/src/api/documents.ts)
- [front/react/src/api/models/documents.ts](../front/react/src/api/models/documents.ts)
- [front/react/src/documents/pageLayout.ts](../front/react/src/documents/pageLayout.ts)
- [front/react/src/documents/styleMapping.ts](../front/react/src/documents/styleMapping.ts)
- [front/react/src/pages/documents/CreateDocumentPage.tsx](../front/react/src/pages/documents/CreateDocumentPage.tsx)
- [front/react/src/pages/documents/ImportDocumentPanel.tsx](../front/react/src/pages/documents/ImportDocumentPanel.tsx)
- [front/react/src/pages/editor/BlockEditor.tsx](../front/react/src/pages/editor/BlockEditor.tsx)
- [front/react/src/pages/editor/DocumentImageEditor.tsx](../front/react/src/pages/editor/DocumentImageEditor.tsx)
- [front/react/src/pages/editor/DocumentInspector.tsx](../front/react/src/pages/editor/DocumentInspector.tsx)
- [front/react/src/pages/editor/DocumentObject.tsx](../front/react/src/pages/editor/DocumentObject.tsx)
- [front/react/src/pages/editor/DocumentObjectCaption.tsx](../front/react/src/pages/editor/DocumentObjectCaption.tsx)
- [front/react/src/pages/editor/DocumentTableEditor.tsx](../front/react/src/pages/editor/DocumentTableEditor.tsx)
- [front/react/src/pages/editor/DocumentToolbar.tsx](../front/react/src/pages/editor/DocumentToolbar.tsx)
- [front/react/src/pages/editor/ImportedDocumentContents.tsx](../front/react/src/pages/editor/ImportedDocumentContents.tsx)
- [front/react/src/pages/editor/ImportedImageCaption.tsx](../front/react/src/pages/editor/ImportedImageCaption.tsx)
- [front/react/src/pages/editor/inlineFormatting.ts](../front/react/src/pages/editor/inlineFormatting.ts)
- [front/react/src/pages/editor/numbering.ts](../front/react/src/pages/editor/numbering.ts)
- [front/react/src/pages/editor/paginateEditor.ts](../front/react/src/pages/editor/paginateEditor.ts)
- [front/react/src/pages/editor/ServerDocumentEditor.tsx](../front/react/src/pages/editor/ServerDocumentEditor.tsx)
- [front/react/src/pages/home/HomePage.tsx](../front/react/src/pages/home/HomePage.tsx)
- [front/react/tests/document-formatting.test.ts](../front/react/tests/document-formatting.test.ts)
