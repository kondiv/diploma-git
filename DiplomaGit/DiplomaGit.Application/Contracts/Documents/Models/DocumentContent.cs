namespace DiplomaGit.Application.Contracts.Documents.Models;

public sealed record DocumentContent
{
    public IReadOnlyCollection<DocumentBlock> Blocks { get; init; } = [];

    public static DocumentContent AcademicDraft() => new()
    {
        Blocks =
        [
            new DocumentBlock
            {
                Type = DocumentBlockType.StructuralHeading,
                Text = "СОДЕРЖАНИЕ"
            }
        ]
    };
}
