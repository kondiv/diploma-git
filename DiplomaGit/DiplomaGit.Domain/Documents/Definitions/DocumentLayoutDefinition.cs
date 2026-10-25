using System.Text.Json.Serialization;

using System.Text.Json;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DocumentLayoutDefinition
{
    public required PageLayoutDefinition Page { get; init; }
    public required HeaderFooterDefinition HeaderFooter { get; init; }
    public required PageNumberingDefinition PageNumbering { get; init; }
    public PrintMode PrintMode { get; init; } = PrintMode.OneSided;
    public string DefaultLanguageTag { get; init; } = "ru-RU";
    public bool AutoHyphenation { get; init; }

    public static DocumentLayoutDefinition Gost7322017() => new()
    {
        Page = new PageLayoutDefinition
        {
            Size = PageSize.A4,
            Orientation = PageOrientation.Portrait,
            MarginLeftMm = 30,
            MarginRightMm = 15,
            MarginTopMm = 20,
            MarginBottomMm = 20,
            Columns = new PageColumnsDefinition()
        },
        HeaderFooter = new HeaderFooterDefinition
        {
            HeaderDistanceMm = 12.5m,
            FooterDistanceMm = 10,
            DifferentFirstPage = true,
            Header = HeaderFooterContentDefinition.Empty,
            Footer = HeaderFooterContentDefinition.Empty
        },
        PageNumbering = new PageNumberingDefinition
        {
            Enabled = true,
            StartAt = 1,
            Format = PageNumberFormat.Arabic,
            Position = PageNumberPosition.BottomCenter,
            ShowOnFirstPage = false
        }
    };
}
