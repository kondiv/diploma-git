using ErrorOr;

namespace DiplomaGit.Application.Groups;

public static class GroupErrors
{
    public static Error NotFound => Error.NotFound(
        "Groups.NotFound",
        "Группа не найдена.");

    public static Error Forbidden => Error.Forbidden(
        "Groups.Forbidden",
        "Недостаточно прав для операции с группой.");

    public static Error MemberNotFound => Error.NotFound(
        "Groups.MemberNotFound",
        "Участник группы не найден.");

    public static Error UserNotFound => Error.NotFound(
        "Groups.UserNotFound",
        "Пользователь не найден.");

    public static Error Conflict(string description) => Error.Conflict(
        "Groups.Conflict",
        description);
}
