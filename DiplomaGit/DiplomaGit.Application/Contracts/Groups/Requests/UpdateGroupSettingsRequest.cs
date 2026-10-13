using System.Text.Json;
using System.Text.Json.Serialization;

namespace DiplomaGit.Application.Contracts.Groups.Requests;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record UpdateGroupSettingsRequest
{
    private bool? _membersCanViewDocuments;

    /// <summary>Отсутствующее поле оставляет настройку неизменной; null не допускается.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? MembersCanViewDocuments
    {
        get => _membersCanViewDocuments;
        init => _membersCanViewDocuments = value
            ?? throw new JsonException("membersCanViewDocuments не может быть null.");
    }
}
