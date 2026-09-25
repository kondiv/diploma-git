namespace DiplomaGit.Application.Styles.Contracts;

public sealed record StyleConfigDto
{
    public string? Padding { get; init; }
}

public sealed record StyleListItemResponse
{
    public Guid Id { get; init; }
    public string Name { get; init; } = null!;
}

public sealed record GetStylesResponse
{
    public IReadOnlyCollection<StyleListItemResponse> Styles { get; init; } = [];
}

public sealed record StyleDetailsResponse
{
    public Guid Id { get; init; }
    public string Name { get; init; } = null!;
    public StyleConfigDto Config { get; init; } = new();
}

public sealed record CreateStyleRequest
{
    public string Name { get; init; } = null!;
    public StyleConfigDto Config { get; init; } = new();
}

public sealed record CreateStyleResponse
{
    public Guid Id { get; init; }
    public Guid? GroupId { get; init; }
    public string Name { get; init; } = null!;
    public StyleConfigDto Config { get; init; } = new();
}

public sealed record UpdateStyleRequest
{
    public string Name { get; init; } = null!;
    public StyleConfigDto Config { get; init; } = new();
}

public sealed record UpdateStyleResponse
{
    public DateTime UpdatedAtUtc { get; init; }
}