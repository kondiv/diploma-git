// Проверяет описание перечислений и контрактов документов в OpenAPI.
using DiplomaGit.Application.Contracts.Invitations.Requests;
using System.Text.Json;
using DiplomaGit.Application.Collaboration;
using DiplomaGit.Controllers;
using DiplomaGit.Domain.Groups;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Xunit;

namespace DiplomaGit.UnitTests.OpenApi;

public sealed class EnumSchemaTests
{
    [Fact]
    public async Task NativeOpenApiGenerationPreservesEnumValuesAndControllerJsonContract()
    {
        // Arrange
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Testing",
            ApplicationName = typeof(InvitationsController).Assembly.GetName().Name
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Authority"] = "https://issuer.test",
            ["Jwt:Issuer"] = "https://issuer.test",
            ["Jwt:Audience"] = "test"
        });
        builder.Services.AddPresentation(builder.Configuration);
        await using var app = builder.Build();
        app.MapControllers();
        await using var scope = app.Services.CreateAsyncScope();
        var provider = scope.ServiceProvider.GetRequiredKeyedService<IOpenApiDocumentProvider>("v1");
        var jsonOptions = scope.ServiceProvider.GetRequiredService<IOptions<Microsoft.AspNetCore.Mvc.JsonOptions>>()
            .Value.JsonSerializerOptions;

        // Act
        var document = await provider.GetOpenApiDocumentAsync();
        var schemas = document.Components!.Schemas!;

        var request = JsonSerializer.Deserialize<SendInvitationRequest>(
            "{\"email\":\"a@a.a\",\"lifetime\":3}", jsonOptions);
        var recordedException1 = Record.Exception(() => JsonSerializer.Deserialize<SendInvitationRequest>(
            "{\"email\":\"a@a.a\",\"lifetime\":\"ThreeDays\"}", jsonOptions));
        var recordedException2 = Record.Exception(() => JsonSerializer.Deserialize<SendInvitationRequest>(
            "{\"email\":\"a@a.a\",\"lifetime\":\"3\"}", jsonOptions));
        var recordedException3 = Record.Exception(() => JsonSerializer.Deserialize<SendInvitationRequest>(
            "{\"email\":\"a@a.a\",\"lifetime\":1.5}", jsonOptions));
        var defaultLifetime = JsonSerializer.Deserialize<SendInvitationRequest>("{\"email\":\"a@a.a\"}", jsonOptions);
        var unlimitedLifetime = JsonSerializer.Deserialize<SendInvitationRequest>("{\"email\":\"a@a.a\",\"lifetime\":null}", jsonOptions);
        var serializedStatus = JsonSerializer.Serialize(InvitationStatus.Pending, jsonOptions);

        // Assert
        Assert.False(schemas.ContainsKey("InvitationLifetime"));
        Assert.Contains("/api/v1/documents/import", document.Paths.Keys);
        var importOperation = document.Paths["/api/v1/documents/import"].Operations!.Values.Single();
        var importSchema = importOperation.RequestBody!.Content!["multipart/form-data"].Schema!;
        var importSchemas = ExpandSchema(importSchema).ToArray();
        var importFields = importSchemas.SelectMany(schema => schema.Properties?.Keys ?? Enumerable.Empty<string>()).ToArray();
        Assert.Contains("file", importFields);
        Assert.Contains("styleId", importFields);
        Assert.DoesNotContain("styleId", importSchemas.SelectMany(schema => schema.Required ?? new HashSet<string>()));
        Assert.DoesNotContain("/api/v1/groups/{groupId}/documents/import", document.Paths.Keys);
        AssertEnumValues(schemas[nameof(InvitationStatus)], Enum.GetNames<InvitationStatus>());
        AssertEnumValues(schemas[nameof(GroupRole)], Enum.GetNames<GroupRole>());

        Assert.Equal(3, request!.Lifetime);
        Assert.IsType<JsonException>(recordedException1);
        Assert.IsType<JsonException>(recordedException2);
        Assert.IsType<JsonException>(recordedException3);
        Assert.Equal(3, defaultLifetime!.Lifetime);
        Assert.Null(unlimitedLifetime!.Lifetime);
        Assert.Equal("\"Pending\"", serializedStatus);
    }

    private static IEnumerable<IOpenApiSchema> ExpandSchema(IOpenApiSchema schema)
    {
        yield return schema;
        foreach (var child in schema.AllOf ?? [])
        {
            foreach (var nested in ExpandSchema(child))
            {
                yield return nested;
            }
        }
    }

    private static void AssertEnumValues(IOpenApiSchema schema, string[] expected)
    {
        Assert.Equal(expected, schema.Enum!.Select(x => x!.GetValue<string>()).ToArray());
    }
}
