using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Documents;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Application.Users.Services;
using DiplomaGit.Application.Users.Validation;
using DiplomaGit.Authentication;
using DiplomaGit.Exceptions;
using DiplomaGit.Filters;
using DiplomaGit.OpenApi;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text.Json.Serialization;

namespace DiplomaGit;

public static class DependencyInjection
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddApplication()
        {
            services.AddValidatorsFromAssemblyContaining<ExternalIdentityValidator>();
            services.AddScoped<ICurrentUserProvider, CurrentUserProvider>();
            services.AddScoped<IUserService, UserService>();
            services.AddScoped<IGroupService, GroupService>();
            services.AddScoped<IDocumentService, DocumentService>();

            return services;
        }

        public IServiceCollection AddPresentation(IConfiguration configuration)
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
            services.AddScoped<RequestValidationFilter>();
            services.AddControllers(options =>
                options.Filters.AddService<RequestValidationFilter>())
                .AddJsonOptions(options =>
                    options.JsonSerializerOptions.Converters.Add(
                        new JsonStringEnumConverter(allowIntegerValues: false)));
            services.AddOpenApi(options =>
            {
                options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
                options.AddOperationTransformer<BearerSecurityRequirementTransformer>();
            });
            services.AddProblemDetails();
            services.AddExceptionHandler<GlobalExceptionHandler>();

            return services;
        }
    }
}
