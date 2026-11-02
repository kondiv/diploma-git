using System.Text.Json.Serialization;

using System.Text.Json;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DocumentStyleDefinition
{
    public const int CurrentSchemaVersion = 2;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public required DocumentLayoutDefinition Layout { get; init; }
    public required SemanticBlockStylesDefinition BlockStyles { get; init; }
    public required DocumentRulesDefinition Rules { get; init; }
    public InlineStylesDefinition InlineStyles { get; init; } = new();
    public IReadOnlyCollection<SectionStyleOverrideDefinition> SectionOverrides { get; init; } = [];

    /// <summary>Полный снимок schemaVersion 1, сохранённый миграцией без потери пользовательских полей.</summary>
    public JsonElement? LegacyConfiguration { get; init; }

    public static DocumentStyleDefinition Gost7322017() => GostStyleProfile.Create();
}
