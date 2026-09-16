namespace DiplomaGit.Domain.Users;

public sealed record UserRuleViolation(
    string Code,
    string Field,
    string Description);
