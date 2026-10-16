using ErrorOr;

namespace DiplomaGit.Application.Collaboration;

public static class InvitationErrors
{
    public static Error NotFound => Error.NotFound("Invitations.NotFound", "Ресурс не найден.");

    public static Error Forbidden => Error.Forbidden("Invitations.Forbidden", "Недостаточно полномочий.");

    public static Error GroupUnavailable => Error.Conflict("Invitations.GroupUnavailable", "Группа недоступна для изменений.");

    public static Error AlreadyMember => Error.Conflict("Invitations.AlreadyMember", "Пользователь с этим email уже состоит в группе.");

    public static Error AmbiguousEmail => Error.Conflict("Invitations.AmbiguousEmail", "Email связан с несколькими пользователями.");

    public static Error InvalidRequest => Error.Validation("Invitations.Invalid", "Некорректные параметры приглашения.");

    public static Error InvalidState(string message) => Error.Conflict("Invitations.State", message);

    public static Error InvalidLinkId => Error.Validation("Invitations.LinkId", "Пустой идентификатор приглашения.");

    public static Error InvalidLinkConfiguration => Error.Failure(
        "Invitations.LinkConfiguration", "Не удалось сформировать ссылку: адрес приложения не настроен корректно.");
}
