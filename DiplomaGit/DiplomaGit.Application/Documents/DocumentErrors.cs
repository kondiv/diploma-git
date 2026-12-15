// Содержит ошибки сценариев работы с документами и их оформлением.
using ErrorOr;

namespace DiplomaGit.Application.Documents;

public static class DocumentErrors
{
    public static Error VersionNotFound => Error.NotFound(
        "Documents.VersionNotFound", "Версия не найдена.");

    public static Error HistoryUnavailable => Error.Failure(
        "Documents.HistoryUnavailable", "Не удалось обратиться к истории версий.");

    public static Error StaleVersion => Error.Conflict(
        "Documents.StaleVersion", "Документ или история изменились. Обновите данные.");

    public static Error UnchangedVersion => Error.Conflict(
        "Documents.UnchangedVersion", "С последней версии документ не изменился.");

    public static Error InvalidImport => Error.Validation("Documents.InvalidImport",
        "Загрузите корректный DOCX. Файлы с паролем и макросами не поддерживаются.");

    public static Error ImportPersonalOnly => Error.Validation("Documents.ImportPersonalOnly",
        "Загрузка DOCX доступна только в личное пространство. Загрузка в группу запрещена.");

    public static Error UnsupportedImportedEdit => Error.Validation("Documents.UnsupportedImportedEdit",
        "Это изменение затрагивает сложную структуру импортированного DOCX. Исходный файл сохранён без изменений.");

    public static Error DuplicateBlockIds => Error.Validation("Documents.DuplicateBlockIds",
        "Документ содержит повторяющиеся идентификаторы блоков. Обновите страницу и повторите изменение.");

    public static Error TemplateNotFound => Error.NotFound("Documents.TemplateNotFound", "Шаблон не найден или недоступен.");
    public static Error StyleInUse => Error.Conflict("Documents.StyleInUse", "Стиль используется документом или шаблоном. Сначала назначьте другой стиль.");
    public static Error NotFound => Error.NotFound(
        "Documents.NotFound",
        "Документ не найден.");

    public static Error Forbidden => Error.Forbidden(
        "Documents.Forbidden",
        "Недостаточно прав для операции с документом.");

    public static Error StyleNotFound => Error.NotFound(
        "Documents.StyleNotFound",
        "Стиль не найден.");

    public static Error GroupNotFound => Error.NotFound(
        "Documents.GroupNotFound",
        "Группа не найдена.");

    public static Error ShareLinkNotFound => Error.NotFound(
        "Documents.ShareLinkNotFound",
        "Ссылка недействительна, уже использована или срок её действия истёк.");

    public static Error CannotClaimOwnShareLink => Error.Validation(
        "Documents.CannotClaimOwnShareLink",
        "Владелец документа не может использовать собственную ссылку приглашения.");

    public static Error PersonalAccessOnly => Error.Validation(
        "Documents.PersonalAccessOnly",
        "Персональный доступ выдаётся только для документа без группы.");

    public static Error ContentStorageUnavailable => Error.Failure(
        "Documents.ContentStorageUnavailable",
        "Не удалось сохранить или загрузить содержимое документа.");

    public static Error InvalidStoredContent => Error.Failure(
        "Documents.InvalidStoredContent",
        "Сохранённый файл документа повреждён или имеет неподдерживаемый формат.");
}
