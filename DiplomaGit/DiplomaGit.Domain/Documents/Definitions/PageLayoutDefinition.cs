// Описывает размеры страницы, поля и параметры её расположения.
using System.Text.Json.Serialization;

using System.Text.Json;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PageLayoutDefinition
{
    /// <summary>Точный размер импортированной страницы. null использует Size/Orientation.</summary>
    public decimal? WidthMm
    {
        get; init;
    }
    public decimal? HeightMm
    {
        get; init;
    }
    public PageSize Size { get; init; } = PageSize.A4;
    public PageOrientation Orientation { get; init; } = PageOrientation.Portrait;
    public decimal MarginLeftMm
    {
        get; init;
    }
    public decimal MarginRightMm
    {
        get; init;
    }
    public decimal MarginTopMm
    {
        get; init;
    }
    public decimal MarginBottomMm
    {
        get; init;
    }
    public decimal GutterMm
    {
        get; init;
    }
    public bool MirrorMargins
    {
        get; init;
    }
    public PageVerticalAlignment VerticalAlignment { get; init; } = PageVerticalAlignment.Top;
    public required PageColumnsDefinition Columns
    {
        get; init;
    }
}
