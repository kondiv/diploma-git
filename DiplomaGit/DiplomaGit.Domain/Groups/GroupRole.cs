namespace DiplomaGit.Domain.Groups;

public enum GroupRole
{
    /// <summary>Рядовой участник группы.</summary>
    Member = 0,

    /// <summary>Руководитель группы. В группе может быть не более одного руководителя.</summary>
    Manager = 1,

    /// <summary>Проверяющий документы группы.</summary>
    Reviewer = 2
}
