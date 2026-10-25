using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

/// <summary>Materializes point-based spacing as an OOXML auto interval for Google Docs import.</summary>
internal static class BaselineGoogleDocsLineSpacing
{
    public static decimal AutoUnits(ParagraphStyleDefinition paragraph)
    {
        var spacing = paragraph.LineSpacing;
        if (spacing.Mode == LineSpacingMode.Multiple)
            return Math.Round(spacing.Value * 240, MidpointRounding.AwayFromZero);

        var fontSize = Math.Round(paragraph.FontSizePt * 2, MidpointRounding.AwayFromZero) / 2;
        var lineBox = paragraph.FontFamily.Trim().ToLowerInvariant() switch
        {
            "times new roman" or "arial" => 2355m / 2048,
            "calibri" => 2500m / 2048,
            "georgia" => 2327m / 2048,
            "cambria" => 2401m / 2048,
            _ => 1.15m
        };
        var natural = fontSize * lineBox;
        var points = spacing.Mode == LineSpacingMode.AtLeast ? Math.Max(spacing.Value, natural) : spacing.Value;
        return Math.Max(1, Math.Round(points / natural * 240, MidpointRounding.AwayFromZero));
    }
}
