using System.Text.Json.Serialization;

namespace DiplomaGit.Notifications;

public static class NotificationRegistrationExtensions
{
    public static IServiceCollection AddNotificationPresentation(this IServiceCollection services)
    {
        services.AddSignalR().AddJsonProtocol(options =>
            options.PayloadSerializerOptions.Converters.Add(
                new JsonStringEnumConverter(allowIntegerValues: false)));

        return services;
    }
}
