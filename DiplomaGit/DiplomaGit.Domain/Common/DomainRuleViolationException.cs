namespace DiplomaGit.Domain.Common;

public sealed class DomainRuleViolationException : Exception
{
    public DomainRuleViolationException(string code, string field, string message)
        : base(message)
    {
        Code = code;
        Field = field;
    }

    public string Code { get; }

    public string Field { get; }
}
