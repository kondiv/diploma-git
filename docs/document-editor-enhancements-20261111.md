# Проверка редактора — 11.11.2026

Статус: реализовано и проверено локально. Контейнеры API и frontend обновлены, commit и push не выполнялись.

## Поведение

- Контрольный список с отметками выполненных пунктов; Enter продолжает список, пустой пункт завершает его. Смена типа абзаца снимает отметку.
- Выравнивание выбранных абзацев слева, по центру, справа и по ширине. Для таблицы применяется к тексту ячеек, для изображения — к его положению на строке.
- При выборе изображения или таблицы появляется кнопка удаления, в том числе для объектов без подписи.
- Убраны проверки размера DOCX в браузере/API, PNG/JPEG, общей длины Base64 и лимиты тела запроса nginx/Kestrel для документов. Типы файлов и структурные проверки сохранены.
- Ручные свойства читаются и записываются в DOCX. Отметка экспортируется видимым символом; Google Docs показывает его как символ, а не собственный интерактивный контрольный список.

## Проверки

- `dotnet restore` — успешно.
- `dotnet build --configuration Release` — успешно, без предупреждений.
- `dotnet test --configuration Release --no-build` — 386 успешных тестов. Новые проверки покрывают четыре выравнивания, отметки списка, реальное `w:jc`, таблицы с подписью/без подписи и валидацию изображения больше прежнего лимита.
- `npm run lint` — без предупреждений.
- `npm run test:documents` — 20 успешных тестов.
- `npm run build` — успешно.
- `docker compose config --quiet` и сборка/запуск локальных контейнеров — успешно.
- `git diff --check` — без ошибок.

## Браузер внутри Codex

Создан отдельный тестовый документ. Отмеченный пункт с выравниванием по центру сохранился после перезагрузки. Экспорт загружен в Google Docs: визуально отображаются текст, отметка и выравнивание по центру; Google Docs показывает «Сохранено на Диске».

PNG 3 632 273 байта вставлен без подписи, выровнен справа, сохранён и повторно открыт. Нажатие на фотографию показывает «Удалить фотографию». После удаления и повторного открытия изображение отсутствует.

В таблице без подписи заполнена ячейка и применено выравнивание справа. После перезагрузки текст и вычисленное CSS-выравнивание `right` сохранены.

DOCX 33 580 566 байт распознан и сохранён через страницу импорта. Файл содержит дополнительную неиспользуемую ZIP-запись для проверки снятого ограничения размера файла; интерфейс импорта передаёт серверу разобранные блоки, а не весь исходный ZIP. Отмеченный пункт собственного экспорта восстановлен как интерактивная отметка BranchEd.

## Границы

Защита серверного распаковщика DOCX от суммарного распакованного объёма больше 128 МиБ и ограничения структуры сохранены. Автоматическая проверка безопасности отклонила снятие защиты распаковки из-за риска исчерпания ресурсов; выбран безопасный вариант с удалением только лимитов загрузки/изображений. Максимальный практический размер зависит от памяти и времени обработки.

Сторонние редакторы могут удалять служебные атрибуты DOCX при повторном экспорте. Схема БД и зависимости не менялись.

## Изменённые файлы

- `DiplomaGit/DiplomaGit.Application/Contracts/Documents/Models/DocumentBlock.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/DocumentErrors.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/DocumentImportLimits.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/DocumentService.Import.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/Validation/DocumentObjectValidation.cs`
- `DiplomaGit/DiplomaGit.Application/Documents/Validation/UpdateDocumentRequestValidator.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocx.Editing.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/ImportedDocx.Reading.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/ServerDocumentPaginator.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/WordDocumentFormatting.Objects.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/WordDocumentFormatting.Reading.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/WordDocumentFormatting.Writing.cs`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/WordDocumentFormatting.cs`
- `DiplomaGit/DiplomaGit/Controllers/DocumentsController.cs`
- `DiplomaGit/DiplomaGit/Program.cs`
- `docs/document-versioning.md`
- `front/react/nginx.conf.template`
- `front/react/src/api/models/documents.ts`
- `front/react/src/documents/contentMapping.ts`
- `front/react/src/documents/docxImport.ts`
- `front/react/src/pages/documents/ImportDocumentPage.tsx`
- `front/react/src/pages/editor/BlockEditor.module.css`
- `front/react/src/pages/editor/BlockEditor.tsx`
- `front/react/src/pages/editor/DocumentImageEditor.tsx`
- `front/react/src/pages/editor/DocumentObject.tsx`
- `front/react/src/pages/editor/DocumentTableEditor.tsx`
- `front/react/src/pages/editor/DocumentToolbar.tsx`
- `front/react/src/pages/editor/PagedDocument.module.css`
- `front/react/src/pages/editor/ServerDocumentEditor.tsx`
- `DiplomaGit/DiplomaGit.Infrastructure/Documents/WordDocumentFormatting.Manual.cs`
- `DiplomaGit/DiplomaGit.UnitTests/Infrastructure/Documents/ManualFormattingTests.cs`

## Исправление центрирования без красной строки

После пользовательской проверки обнаружено, что ручное центрирование наследовало красную строку 12,5 мм. Она смещала короткую первую строку относительно центра области текста. Уточнённое требование: сохранять поля страницы, но не учитывать красную строку при центрировании.

Исправлены `paragraphAlignment.ts`, `BlockEditor.tsx`, `DocumentTableEditor.tsx`, `WordDocumentFormatting.Manual.cs`, `ServerDocumentPaginator.cs`; обновлены `ManualFormattingTests.cs` и `document-versioning.md`. При явном Center/Right первая строка имеет нулевой отступ, включая DOCX. Для Left/Justify обычный документ использует отступ профиля.

Проверка: в приложении создан документ «Центр без красной строки — проверка» с текстом «Короткий текст». После центрирования и перезагрузки вычисленный `text-indent` равен 0, отклонение середины текста от середины области абзаца — менее 0,01 px. Скачанный DOCX содержит `w:jc=center` и `w:ind firstLine=0`; файл загружен в Google Docs и визуально проверен. Отдельно создан тот же текст средствами Google Docs и применены центрирование и выравнивание по ширине. У короткой последней строки Justify оставляет обычное положение слева — не растягивает её.

Повторные проверки исправления: .NET restore/build — успешно; 386 тестов — успешно; frontend lint/build и 20 тестов документов — успешно; `git diff --check` — успешно. Локальные контейнеры обновлены.

## Списки и содержание исходной курсовой

Проверен файл пользователя «Курсач (1).docx». Локальный цикл Import → Read → UpdateImported сохранил схему нумерации и поля содержания. Через обновлённую страницу личного импорта файл загружен, сохранён под названием «Курсач — проверка исходного оформления» и скачан. Сравнение OOXML с исходником: `word/numbering.xml` совпадает побайтно; совпадают все 57 `numPr`, 16 `instrText`, 582 `w:t`, секция и 9 разрывов. В Google Docs заголовок содержания и строки с номерами страниц отображаются вместе. Для уже пересобранных старым импортом файлов требуется повторный импорт оригинала — утраченную структуру нельзя восстановить из упрощённых блоков.

Добавлены Tab/Shift+Tab и сохраняемый признак `listIncludeParentNumbers`. Проверены новые пункты `1.`, `1.1.`, `1.2.`, `2.`. Уровень ограничен предыдущим пунктом и девятью уровнями. Изменения: `listIndent.ts`, `BlockEditor.tsx`, `numbering.ts`, DTO `DocumentBlock`/`ServerBlock`, `WordDocumentFormatting.Writing.cs`, `.Reading.cs`, идентичности блоков и `DocumentLayoutNumbering.cs`; шаг визуального отступа берётся из профиля. Для импортированных списков используются исходные `displayNumber`. Предпросмотр `DocumentContents.tsx` показывает исходные строки и номера; reader `ImportedDocx.Contents.cs` поддерживает начало TOC в обычном абзаце, а не только в sdt-контейнере.

Проверки: 387 .NET-тестов, 21 тест фронтенда, линтер и обе сборки проходят; итоговая .NET-сборка без предупреждений; `git diff --check` без ошибок. Временный тест с абсолютным путём к пользовательскому файлу удалён; сам пользовательский документ в репозиторий не добавлен. Контейнеры локального приложения обновлены.

## Повторная проверка реальных переносов

Исправлены именно свойства переноса, а не только сохранность XML: `WordDocumentFormatting.KeepRelated.cs`, `ImportedDocxPackage.cs`, `WordDocumentFormatting.cs`, `ServerDocumentPaginator.cs`, `WordDocumentFormatting.Writing.cs`, `BlockEditor.tsx`, `paginateEditor.ts` и DTO флага связи. Добавлен интеграционный `KeepRelatedTests.cs`: проверяет экспортированные keepNext и заполненный PAGEREF. Предыдущая проверка совпадения исходных XML не подтверждала переносы в Google Docs.

Через приложение загружен исходный файл пользователя, создана копия «Курсач — связанные подписи и содержание», скачана и открыта в Google Docs. Визуально проверены: содержание с заголовком и номерами на одном листе; рисунок 2.7 и его подпись на одном листе; список задач с подпунктами 3.1–3.4 и продолжением родительского счётчика 4, 5. Сохранены снимки `figure-caption-together.png` и `original-list-layout.png` в рабочей папке чата. Исходный пользовательский DOCX не изменялся.

Проверки окончательного кода: 388 .NET-тестов, 21 тест фронтенда, lint, обе сборки и diff-check прошли. Локальные frontend/API обновлены. Объекты выше рабочей области целого листа требуют уменьшения или допускают разрыв: вместить такую группу целиком на лист невозможно.

## Рисунок 2.6 и границы таблиц

Повторный дефект был вызван неверным выбором пары: отдельная подпись между двумя рисунками связывалась со следующим объектом. Подпись рисунка теперь связывается с предыдущим изображением, а у самой подписи снимается продолжение цепочки на следующий рисунок. Для таблиц подпись сверху связывается со следующей таблицей.

`WordDocumentFormatting.TableBounds.cs` ограничивает ширину таблицы с учётом отступа и параметров активной секции; согласованно пересчитывает gridCol/tcW и вложенные таблицы, включает фиксированный макет и разрешает перенос содержимого. Изображения, не помещающиеся в рабочую область с запасом под подпись, уменьшаются пропорционально. Устранён дублирующий вызов подгонки размеров. Файлы проверок: `ImportedTableBoundsTests.cs`, `KeepRelatedTests.cs`.

В Google Docs визуально проверена актуальная копия «Курсач — исправлены подписи и таблицы»: рисунок 2.6 и его подпись на листе 17; таблица с services.AddDbContext полностью находится в границах листа. Снимки: `figure-26-whole-page.png`, `table-bounds-verified.png`. Проверенная копия DOCX находится в рабочей папке чата. Исходный DOCX пользователя не изменялся.

После согласования изменений сборка без предупреждений, 390 .NET-тестов успешны; diff-check без ошибок.
