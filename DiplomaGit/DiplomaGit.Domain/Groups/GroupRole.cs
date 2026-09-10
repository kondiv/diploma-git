namespace DiplomaGit.Domain.Groups;

public enum GroupRole
{
    /// <summary>Рядовой участник группы.</summary>
    Member = 0,

    /// <summary>Руководитель группы. Управляет составом и ролями участников.</summary>
    Manager = 1,

    /// <summary>Проверяющий. Назначается только руководителем группы.</summary>
    Reviewer = 2
}