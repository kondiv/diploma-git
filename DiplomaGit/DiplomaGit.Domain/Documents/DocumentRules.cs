using System.Text;
using System.Text.Json;

namespace DiplomaGit.Domain.Documents;

internal static class DocumentRules
{
    public static void RequireId(Guid id, string parameterName)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Идентификатор не может быть пустым.", parameterName);
    }

    public static string Name(string value, int maxLength, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        var name = value.Trim();
        if (name.Length > maxLength)
            throw new ArgumentException($"Название не может превышать {maxLength} символов.", parameterName);
        return name;
    }

    public static string StorageKey(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        if (Encoding.UTF8.GetByteCount(value) > DocumentConstraints.StorageKeyMaxBytes)
            throw new ArgumentException($"Ключ S3 не может превышать {DocumentConstraints.StorageKeyMaxBytes} байта в UTF-8.", nameof(value));
        return value;
    }

    public static string JsonObject(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        try
        {
            using var document = JsonDocument.Parse(value);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw new ArgumentException("Конфигурация должна быть JSON-объектом.", parameterName);
            return JsonSerializer.Serialize(document.RootElement);
        }
        catch (JsonException exception)
        {
            throw new ArgumentException("Конфигурация должна содержать корректный JSON.", parameterName, exception);
        }
    }
}
