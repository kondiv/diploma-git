using System.Text.Json.Nodes;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DiplomaGit.Infrastructure.Documents;

public static class SystemDocumentStyleSynchronization
{
    public static readonly Guid GostStyleId = Guid.Parse("019a68f0-0000-7000-8000-000000000001");

    /// <summary>Синхронизирует только засеянный системный профиль. Документы и личные стили не изменяет.</summary>
    public static async Task SynchronizeSystemDocumentStyleAsync(this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        var definition = DocumentStyleDefinition.Gost7322017();
        
        var expected = DocumentStyle.CreateSystem("ГОСТ 7.32-2017", definition).FormattingJson;
        
        await using var scope = services.CreateAsyncScope();
        
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var systemStyle = db.DocumentStyles.Where(style => style.Id == GostStyleId
            && style.CreatedByUserId == null && style.GroupId == null);
        
        var current = await systemStyle.Select(style => style.FormattingJson).SingleOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Системный стиль ГОСТ отсутствует. Выполните миграции базы данных перед запуском API.");
        
        if (JsonNode.DeepEquals(JsonNode.Parse(current), JsonNode.Parse(expected))) return;
        
        await systemStyle.ExecuteUpdateAsync(setters => setters
            .SetProperty(style => style.FormattingJson, expected)
            .SetProperty(style => style.UpdatedAtUtc, DateTime.UtcNow), cancellationToken);
    }
}
