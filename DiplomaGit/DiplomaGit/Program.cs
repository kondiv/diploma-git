using DiplomaGit;
using DiplomaGit.Infrastructure;
using DiplomaGit.Infrastructure.Documents;
using DiplomaGit.Logging;
using DiplomaGit.OpenApi;
using DiplomaGit.Notifications;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddStructuredLogging();

// Документы содержат изображения в JSON, поэтому лимит нужен и для сохранения.
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = null);

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddPresentation(builder.Configuration);

var app = builder.Build();
await app.Services.SynchronizeSystemDocumentStyleAsync();

app.UseStructuredRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.MapScalarApiReference(options =>
        options.AddPreferredSecuritySchemes(OpenApiSecuritySchemes.Bearer));
}

app.UseExceptionHandler();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapNotificationEndpoints();

app.Run();
