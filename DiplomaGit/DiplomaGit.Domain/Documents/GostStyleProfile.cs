namespace DiplomaGit.Domain.Documents;

/// <summary>Загружает независимый проверенный снимок системного профиля из единственного JSON-источника.</summary>
internal static class GostStyleProfile
{
    internal static DocumentStyleDefinition Create()
    {
        using var stream = typeof(GostStyleProfile).Assembly.GetManifestResourceStream("DiplomaGit.Gost7322017.json")
            ?? throw new InvalidOperationException("Не найден JSON системного профиля ГОСТ.");
        
        using var reader = new StreamReader(stream);
        return DocumentDefinitionJson.DeserializeStyle(reader.ReadToEnd());
    }
}
