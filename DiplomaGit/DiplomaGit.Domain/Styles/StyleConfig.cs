using DiplomaGit.Domain.Groups;

namespace DiplomaGit.Domain.Styles;

public sealed record StyleConfig
{
    public string? Padding { get; init; }

    public static StyleConfig Empty { get; } = new();

    public StyleConfig WithPadding(string? padding) =>
        this with { Padding = NormalizePadding(padding) };

    private static string? NormalizePadding(string? padding)
    {
        if (string.IsNullOrWhiteSpace(padding))
            return null;

        var trimmed = padding.Trim();
        
        return trimmed;
    }
}