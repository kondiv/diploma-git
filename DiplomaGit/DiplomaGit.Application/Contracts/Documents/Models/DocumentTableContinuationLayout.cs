using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Contracts.Documents.Models;

public sealed record DocumentTableContinuationLayout(int PageIndex, double TopMm, double HeightMm,
    string Text, ParagraphStyleDefinition Paragraph);
