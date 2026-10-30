using DiplomaGit.Domain.Users;
using ErrorOr;

namespace DiplomaGit.Application.Users.Errors;

public static class UserErrors
{
    public static Error EmailVerificationRequired => Error.Forbidden(
        "User.EmailVerificationRequired",
        "Подтвердите email и обновите сессию, чтобы создавать группы и отправлять приглашения.");

    public static Error Unauthenticated => Error.Unauthorized(
        "User.Unauthenticated",
        "Для выполнения операции необходимо войти в систему.");

    public static Error MissingIdentityClaim(string claimType) => Error.Unauthorized(
        "User.MissingIdentityClaim",
        $"В токене отсутствует обязательное поле '{claimType}'.");

    public static Error InvalidEmailVerifiedClaim => Error.Unauthorized(
        "User.InvalidEmailVerifiedClaim",
        "Поле email_verified в токене должно содержать true или false.");

    public static Error InvalidIdentityClaim(UserRuleViolation violation) => Error.Unauthorized(
        violation.Code,
        violation.Description);

    public static Error NotFound(Guid userId) => Error.NotFound(
        "User.NotFound",
        $"Пользователь '{userId}' не найден.");

    public static Error AvatarNotFound(Guid userId) => Error.NotFound(
        "User.AvatarNotFound",
        $"У пользователя '{userId}' нет аватара.");

    public static Error EmptyAvatar => Error.Validation(
        "User.EmptyAvatar",
        "Файл аватара не может быть пустым.");

    public static Error AvatarTooLarge(long maxBytes) => Error.Validation(
        "User.AvatarTooLarge",
        $"Размер аватара не может превышать {maxBytes} байт.");

    public static Error UnsupportedAvatarFormat => Error.Validation(
        "User.UnsupportedAvatarFormat",
        "Поддерживаются только JPEG, PNG и WebP изображения.");

    public static Error AvatarStorageUnavailable => Error.Failure(
        "User.AvatarStorageUnavailable",
        "Хранилище аватаров временно недоступно.");

    public static Error FromRuleViolation(UserRuleViolation violation) => Error.Validation(
        violation.Code,
        violation.Description);
}
