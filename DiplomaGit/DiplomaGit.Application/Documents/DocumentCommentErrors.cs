using ErrorOr;

namespace DiplomaGit.Application.Documents;

public static class DocumentCommentErrors
{
    public static Error NotFound => Error.NotFound("DocumentComments.NotFound", "Комментарий не найден.");
    public static Error Forbidden => Error.Forbidden("DocumentComments.Forbidden", "Недостаточно прав для операции с комментарием.");
    public static Error VersionChanged => Error.Conflict("DocumentComments.VersionChanged", "Документ изменился. Обновите его и выберите фрагмент заново.");
    public static Error BlockNotFound => Error.Validation("DocumentComments.BlockNotFound", "Выбранный блок не найден в текущем документе.");
    public static Error InvalidRange => Error.Validation("DocumentComments.InvalidRange", $"Диапазон должен выбирать непустой текст длиной не более {DiplomaGit.Domain.Documents.DocumentComment.MaximumSelectionLength} символов.");
}
