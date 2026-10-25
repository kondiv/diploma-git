namespace DiplomaGit.Application.Contracts.Documents.Models;

public sealed record DocumentImage
{
    public required string DataBase64 { get; init; }
    public required string ContentType { get; init; }
    public string AltText { get; init; } = string.Empty;
    public decimal WidthMm { get; init; } = 120;
    public decimal HeightMm { get; init; } = 80;
}
