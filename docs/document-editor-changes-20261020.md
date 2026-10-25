# Изменения редактора от 20.10.2026

Этот отчёт относится к первоначальному срезу. Последующие правки (вертикальные страницы, свободный выбор оформления с шаблоном, пустой новый документ и редактируемые номера подписей) описаны в [document-editor-refinements-20261020.md](document-editor-refinements-20261020.md).

Реализованы единая подпись таблицы/изображения, шаблоны структуры с выбором при создании, удаление неиспользуемого стиля, отдельные файлы моделей/перечислений/DTO/валидаторов и фиксированная постраничная геометрия браузера.

Повторное сохранение DOCX сохраняет подпись и содержимое объекта. Используемый стиль защищён предварительной проверкой и FK. Новые поля caption/templateId/headingLevel совместимы с прежними документами и конфигурациями; SQL-схема не менялась. Существующая локальная системная структура совместима.

Допущения: шаблон определяет начальную структуру, затем пользователь свободно редактирует документ; обновление шаблона не заменяет существующий текст. Используемые стили не удаляются автоматически. Страницы интерфейса расположены горизонтально, текст течёт между ними. Эталон пользователя — импорт Google Docs, однако совпадение 1:1 с ним не подтверждено; различия движков и сложных элементов остаются риском.

Проверки: OpenXmlValidator и повторное чтение объектов с подписями; создание из шаблона/защита чужого шаблона; права группы; удаление стиля; .NET restore/build/test, фронтенд build/lint/test:documents, go test ./... и go vet ./.... Временный Edge-стенд подтвердил перенос одного длинного абзаца на 13 физических колонок A4 шириной 165 мм, окно подписи и изменение порядка разделов. Это проверка браузера, не Google Docs.

Итог: 290 тестов .NET и 12 тестов фронтенда прошли; сборка Release без предупреждений. Go test/vet, lint и проверка Compose прошли. SQL-миграция в текущем срезе не нужна.

Список файлов, изменённых в текущей задаче (включая выделенные типы; изменения предыдущих задач сохранены):

- `DiplomaGit/DiplomaGit.Application/Contracts/Documents/Models/DocumentBlock.cs`
- `DiplomaGit/DiplomaGit.Application/Contracts/Documents/Models/DocumentContent.cs`
- `DiplomaGit/DiplomaGit.Application/Contracts/Documents/Models/DocumentImage.cs`
- `DiplomaGit/DiplomaGit.Application/Contracts/Documents/Models/DocumentTable.cs`
- `DiplomaGit/DiplomaGit.Application/Contracts/Documents/Models/DocumentTextRun.cs`
- `DiplomaGit/DiplomaGit.Application/Contracts/Documents/Requests/CreateDocumentRequest.cs`
- `DiplomaGit/DiplomaGit.Application/Contracts/Documents/Requests/SaveDocumentTemplateRequest.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/DocumentContentFactory.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/DocumentContext.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/DocumentErrors.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/DocumentMapper.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/DocumentService.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/DocumentStyleService.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/DocumentTemplateService.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/IDocumentRepository.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/IDocumentStyleService.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/IDocumentTemplateRepository.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/IDocumentTemplateService.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/Validation/ApplyDocumentStyleRequestValidator.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/Validation/CreateDocumentRequestValidator.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/Validation/CreateDocumentShareLinkRequestValidator.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/Validation/CreateDocumentStyleRequestValidator.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/Validation/DocumentStyleRequestValidator.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/Validation/SaveDocumentTemplateRequestValidator.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/Validation/UpdateDocumentRequestValidator.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/Validation/UpdateDocumentStyleRequestValidator.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/AdvancedParagraphDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/AppendixRulesDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/BibliographyRulesDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/CaptionLayoutDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/CounterDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/CrossReferenceRulesDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/DocumentLayoutDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/DocumentSectionDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/FootnoteLayoutDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/FormattingControlRulesDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/FormulaLayoutDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/HeaderFooterContentDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/HeaderFooterDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/HeaderFooterOverrideDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/HeadingNumberingRulesDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/InlineStylesDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/LineSpacingDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/ListLayoutDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/ObjectLayoutDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/ObjectNumberingRulesDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/PageColumnsDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/PageLayoutDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/PageLayoutOverrideDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/PageNumberingDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/PageNumberingOverrideDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/ParagraphBordersDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/ParagraphStyleDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/ParagraphStyleOverrideDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/ResolvedSectionStyleDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/SemanticBlockStyleDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/SemanticBlockStyleOverrideDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/TabStopDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/TableLayoutDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/TableOfContentsRulesDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Definitions/TocEntryLayoutDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Document.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/DocumentDefinitionValidator.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/DocumentRulesDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/DocumentStructureDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/DocumentStyleDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/DocumentStyleResolver.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/DocumentTemplate.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/BibliographyOrdering.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/BorderPattern.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/CaptionPosition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/DocumentSectionKind.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/FootnoteMarkerFormat.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/LineSpacingMode.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/ListNumberFormat.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/ManualFormattingPolicy.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/MeasurementUnit.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/NumberingScope.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/PageNumberFormat.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/PageNumberPosition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/PageOrientation.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/PageSize.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/PageVerticalAlignment.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/PrintMode.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/ScriptPosition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/SemanticBlockKind.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/TabAlignment.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/TabLeader.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/TableWidthMode.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/TextAlignment.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/TextTransform.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/Enums/UnderlinePattern.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/SectionStyleOverrideDefinition.cs`
- `DiplomaGit/DiplomaGit.Domain/Documents/SemanticBlockStylesDefinition.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/DependencyInjection.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/WordDocumentFormatting.Captions.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/WordDocumentFormatting.Objects.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Persistence/Repositories/DocumentRepository.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Persistence/Repositories/DocumentTemplateRepository.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Persistence/UnitOfWork.cs`
- `DiplomaGit/DiplomaGit.UnitTests/Application/Documents/DocumentServiceTests.cs`
- `DiplomaGit/DiplomaGit.UnitTests/Application/Documents/DocumentTemplateAndStyleTests.cs`
- `DiplomaGit/DiplomaGit.UnitTests/Infrastructure/Documents/DocumentObjectsTests.cs`
- `DiplomaGit/DiplomaGit.UnitTests/Infrastructure/Documents/OfficeImoDocumentContentCodecTests.cs`
- `DiplomaGit/DiplomaGit/Controllers/DocumentStylesController.cs`
- `DiplomaGit/DiplomaGit/Controllers/DocumentTemplatesController.cs`
- `DiplomaGit/DiplomaGit/Controllers/GroupDocumentTemplatesController.cs`
- `DiplomaGit/DiplomaGit/DependencyInjection.cs`
- `authgateway/internal/server/routes.go`
- `docs/README.md`
- `docs/development.md`
- `docs/document-editor-changes-20261020.md`
- `docs/document-formatting.md`
- `docs/document-templates.md`
- `docs/documents-and-styles.md`
- `docs/product-requirements.md`
- `front/react/src/api/documentTemplates.ts`
- `front/react/src/api/documents.ts`
- `front/react/src/api/models/documentTemplates.ts`
- `front/react/src/api/models/documents.ts`
- `front/react/src/app/AppLayout.tsx`
- `front/react/src/app/router.tsx`
- `front/react/src/demo/styleCss.ts`
- `front/react/src/demo/styleDefaults.ts`
- `front/react/src/demo/types.ts`
- `front/react/src/documents/objectCaptions.ts`
- `front/react/src/documents/pageLayout.ts`
- `front/react/src/documents/serverModel.ts`
- `front/react/src/pages/documents/CreateDocumentPage.tsx`
- `front/react/src/pages/editor/AutoSizeTextarea.tsx`
- `front/react/src/pages/editor/BlockEditor.module.css`
- `front/react/src/pages/editor/BlockEditor.tsx`
- `front/react/src/pages/editor/DocumentObject.tsx`
- `front/react/src/pages/editor/ObjectCaptionDialog.tsx`
- `front/react/src/pages/editor/PagedDocument.module.css`
- `front/react/src/pages/editor/PagedDocument.tsx`
- `front/react/src/pages/editor/ServerEditorPage.tsx`
- `front/react/src/pages/styles/StyleEditorPage.tsx`
- `front/react/src/pages/templates/TemplateSectionsEditor.tsx`
- `front/react/src/pages/templates/TemplatesPage.tsx`
- `front/react/tests/document-formatting.test.ts`

Удалён объединённый DocumentRequestValidators.cs; его классы перенесены в отдельные файлы. WordDocumentObjects.cs переименован в WordDocumentFormatting.Objects.cs.
