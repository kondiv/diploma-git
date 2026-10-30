using System.Text.Json;
using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

internal static class DocumentDefinitionJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    public static string Serialize(DocumentStyleDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        DocumentDefinitionValidator.Validate(definition);
        return JsonSerializer.Serialize(definition, Options);
    }

    public static DocumentStyleDefinition DeserializeStyle(string json) =>
        Deserialize<DocumentStyleDefinition>(json, "стиля");

    public static string Serialize(DocumentStructureDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        DocumentDefinitionValidator.Validate(definition);
        return JsonSerializer.Serialize(definition, Options);
    }

    public static DocumentStructureDefinition DeserializeStructure(string json) =>
        Deserialize<DocumentStructureDefinition>(json, "структуры");

    private static T Deserialize<T>(string json, string definitionName)
    {
        try
        {
            var result = JsonSerializer.Deserialize<T>(json, Options)
                ?? throw new InvalidOperationException($"JSON {definitionName} не содержит значения.");

            switch (result)
            {
                case DocumentStyleDefinition style:
                    DocumentDefinitionValidator.Validate(style);
                    break;
                case DocumentStructureDefinition structure:
                    DocumentDefinitionValidator.Validate(structure);
                    break;
            }

            return result;
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException($"Сохранённый JSON {definitionName} повреждён.", exception);
        }
    }
}
