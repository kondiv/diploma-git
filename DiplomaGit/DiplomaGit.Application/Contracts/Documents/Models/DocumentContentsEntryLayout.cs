namespace DiplomaGit.Application.Contracts.Documents.Models;

public sealed record DocumentContentsEntryLayout(int EntryIndex, IReadOnlyList<DocumentLineLayout> Lines);
