// Задаёт позицию визуальной строки и её границы в исходном UTF-16 тексте блока.
namespace DiplomaGit.Application.Contracts.Documents.Models;

public sealed record DocumentLineLayout(
    int Offset,
    int Length,
    int PageIndex,
    double TopMm,
    double HeightMm);
