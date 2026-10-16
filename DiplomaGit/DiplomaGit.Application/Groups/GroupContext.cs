using DiplomaGit.Domain.Groups;

namespace DiplomaGit.Application.Groups;

public sealed record GroupContext(Guid CurrentUserId, Group Group);
