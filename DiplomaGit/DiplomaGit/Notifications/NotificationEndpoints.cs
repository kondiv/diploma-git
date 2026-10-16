using Microsoft.AspNetCore.Http.Connections;

namespace DiplomaGit.Notifications;

public static class NotificationEndpoints
{
    public const string HubPath = "/api/v1/notifications/hub";

    public static IEndpointConventionBuilder MapNotificationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        return endpoints.MapHub<NotificationsHub>(HubPath, options =>
        {
            options.CloseOnAuthenticationExpiration = true;
            options.Transports = HttpTransportType.WebSockets;
        });
    }
}
