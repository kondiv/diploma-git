using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Collaboration;
using DiplomaGit.Application.Documents;
using DiplomaGit.Infrastructure.Invitations;
using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Infrastructure.Persistence;
using DiplomaGit.Infrastructure.Persistence.Repositories;
using DiplomaGit.Infrastructure.Storage;
using DiplomaGit.Infrastructure.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DiplomaGit.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("DefaultConnection")));

        services.AddOptions<S3StorageOptions>()
            .Bind(configuration.GetSection(S3StorageOptions.SectionName))
            .Validate(
                options => string.IsNullOrWhiteSpace(options.ServiceUrl)
                    || Uri.TryCreate(options.ServiceUrl, UriKind.Absolute, out _),
                "S3 ServiceUrl is invalid.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.Region), "S3 Region is required.")
            .Validate(
                options => string.IsNullOrWhiteSpace(options.AccessKey)
                    == string.IsNullOrWhiteSpace(options.SecretKey),
                "S3 AccessKey and SecretKey must be configured together.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.AvatarBucket),
                "S3 AvatarBucket is required.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.DocumentBucket),
                "S3 DocumentBucket is required.")
            .ValidateOnStart();

        services.AddSingleton<IAmazonS3>(CreateS3Client);
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IAvatarDeletionRepository, AvatarDeletionRepository>();
        services.AddScoped<IGroupRepository, GroupRepository>();
        services.AddScoped<IDocumentRepository, DocumentRepository>();
        services.AddScoped<IDocumentCommentRepository, DocumentCommentRepository>();
        services.AddScoped<IDocumentTemplateRepository, DocumentTemplateRepository>();
        services.AddScoped<IInvitationRepository, InvitationRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddOptions<InvitationLinkOptions>()
            .Bind(configuration.GetSection(InvitationLinkOptions.SectionName))
            .Validate(options => InvitationLinkOptions.IsValid(options.PublicAppUrl),
                "Invitations PublicAppUrl must be an absolute HTTP(S) URL without credentials, query or fragment.")
            .ValidateOnStart();
        services.AddSingleton<IInvitationLinkGenerator, InvitationLinkGenerator>();
        services.AddScoped<IAvatarStorage, S3AvatarStorage>();
        services.AddScoped<IDocumentFileStorage, S3DocumentFileStorage>();
        services.AddSingleton<IDocumentVersionStore, GitDocumentVersionStore>();
        services.AddSingleton<IDocumentContentCodec, OfficeImoDocumentContentCodec>();
        services.AddSingleton<IDocumentPaginator, ServerDocumentPaginator>();

        return services;
    }

    private static IAmazonS3 CreateS3Client(IServiceProvider serviceProvider)
    {
        var options = serviceProvider.GetRequiredService<IOptions<S3StorageOptions>>().Value;
        var configuration = new AmazonS3Config
        {
            ForcePathStyle = options.ForcePathStyle,
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
        };

        if (string.IsNullOrWhiteSpace(options.ServiceUrl))
        {
            configuration.RegionEndpoint = RegionEndpoint.GetBySystemName(options.Region);
        }
        else
        {
            configuration.ServiceURL = options.ServiceUrl;
            configuration.AuthenticationRegion = options.Region;
        }

        return string.IsNullOrWhiteSpace(options.AccessKey)
            ? new AmazonS3Client(configuration)
            : new AmazonS3Client(
                new BasicAWSCredentials(options.AccessKey, options.SecretKey),
                configuration);
    }
}
