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

    public static DocumentLayoutDefinition Gost7322017() => DocumentStyleDefinition.Gost7322017().Layout;
}
