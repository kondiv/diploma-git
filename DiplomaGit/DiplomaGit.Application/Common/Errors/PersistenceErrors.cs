using ErrorOr;

namespace DiplomaGit.Application.Common.Errors;

public static class PersistenceErrors
{
    public static Error NestedTransaction => Error.Failure(
        "Persistence.NestedTransaction", "Вложенная транзакция не поддерживается.");

    public static Error SaveFailed => Error.Failure(
        "Persistence.SaveFailed",
        "Не удалось сохранить изменения.");

    public static Error ConcurrencyConflict => Error.Conflict(
        "Persistence.ConcurrencyConflict",
        "Данные были изменены другим запросом. Повторите операцию.");

    public static Error UserProfileAlreadyExists => Error.Conflict(
        "User.ProfileAlreadyExists",
        "Профиль пользователя уже был создан. Обновите страницу или повторите запрос.");

    public static Error GroupManagerConflict => Error.Conflict(
        "Groups.ManagerConflict",
        "Руководитель группы был изменён другим запросом. Обновите данные и повторите операцию.");

}
