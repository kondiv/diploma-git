using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static class TableCellGeometry
{
    // Match the cell margins materialized in OOXML, including twip rounding.
    internal static decimal ContentWidthMm(decimal cellWidthMm, TableLayoutDefinition layout)
    {
        var paddingTwips = Math.Round(layout.CellPaddingMm * 1440m / 25.4m);
        var paddingMm = paddingTwips * 25.4m / 1440m;
        var borderMm = layout.BorderWidthPt * 25.4m / 72m;

        return Math.Max(0.1m, cellWidthMm - paddingMm * 2 - borderMm);
    }
}
