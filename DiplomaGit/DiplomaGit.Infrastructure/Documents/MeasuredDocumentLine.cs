// Хранит границы строки до распределения измеренного текста по страницам.
namespace DiplomaGit.Infrastructure.Documents;

internal sealed record MeasuredDocumentLine(int Offset, int Length, double HeightMm);
