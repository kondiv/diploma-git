using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Contracts.Documents.Models;

/// <summary>Starts a new page section; subsequent blocks inherit its paper settings.</summary>
public sealed record DocumentPageSetup
{
    public PageSize Size { get; init; } = PageSize.A4;
    public PageOrientation Orientation { get; init; } = PageOrientation.Portrait;
}
