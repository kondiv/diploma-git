using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Application.Users.Services;
using DiplomaGit.Authentication;
using DiplomaGit.Exceptions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace DiplomaGit;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ICurrentUserProvider, CurrentUserProvider>();
        services.AddScoped<IUserService, UserService>();

        return services;
    }

    public static IServiceCollection AddPresentation(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<JwtAuthenticationOptions>()
            .Bind(configuration.GetSection(JwtAuthenticationOptions.SectionName))
            .Validate(
                options => Uri.TryCreate(options.Authority, UriKind.Absolute, out _),
                "JWT Authority must be an absolute URI.")
            .Validate(
                options => Uri.TryCreate(options.Issuer, UriKind.Absolute, out _),
                "JWT Issuer must be an absolute URI.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.Audience), "JWT Audience is required.")
            .ValidateOnStart();

        var jwtConfiguration = configuration
            .GetSection(JwtAuthenticationOptions.SectionName)
            .Get<JwtAuthenticationOptions>()
            ?? new JwtAuthenticationOptions();

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = jwtConfiguration.Authority;
                options.RequireHttpsMetadata = jwtConfiguration.RequireHttpsMetadata;
                options.MapInboundClaims = false;
                options.SaveToken = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtConfiguration.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtConfiguration.Audience,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    RequireSignedTokens = true,
                    ClockSkew = TimeSpan.FromMinutes(1),
                    NameClaimType = "preferred_username"
                };
            });

        services.AddAuthorization();
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentIdentityProvider, ClaimsCurrentIdentityProvider>();
        services.AddControllers();
        services.AddOpenApi();
        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();

        return services;
    }
}
