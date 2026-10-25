using ErrorOr;

namespace DiplomaGit.Application.Documents;

public static class DocumentErrors
{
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
