using Serilog;
using Serilog.Events;

namespace DiplomaGit.Logging;

public static class LoggingBuilderExtensions
{
    extension(WebApplicationBuilder builder)
    {
        public WebApplicationBuilder AddStructuredLogging()
        {
            builder.Logging.ClearProviders();
            builder.Services.AddSerilog((services, configuration) => configuration
                .ReadFrom.Configuration(builder.Configuration)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext()
                .Enrich.WithProperty("Environment", builder.Environment.EnvironmentName));

            return builder;
        }
    }
}

public static class LoggingApplicationExtensions
{
    extension(WebApplication app)
    {
        public WebApplication UseStructuredRequestLogging()
        {
            app.UseSerilogRequestLogging(options =>
            {
                options.GetLevel = static (context, _, exception) =>
                    exception is not null || context.Response.StatusCode >= 500
                        ? LogEventLevel.Error
                        : context.Response.StatusCode >= 400
                            ? LogEventLevel.Warning
                            : LogEventLevel.Information;

                options.EnrichDiagnosticContext = static (diagnosticContext, context) =>
                {
                    diagnosticContext.Set("RequestHost", context.Request.Host.Value);
                    diagnosticContext.Set("RequestScheme", context.Request.Scheme);
                    diagnosticContext.Set("RequestProtocol", context.Request.Protocol);
                    diagnosticContext.Set("TraceIdentifier", context.TraceIdentifier);
                };
            });

            return app;
        }
    }
}
