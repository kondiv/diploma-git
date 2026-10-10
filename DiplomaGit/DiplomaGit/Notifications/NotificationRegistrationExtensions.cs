using Quartz;
using System.Text.Json.Serialization;

namespace DiplomaGit.Notifications;

public static class NotificationRegistrationExtensions
{
    public static IServiceCollection AddNotificationPresentation(this IServiceCollection services)
    {
        services.AddSignalR().AddJsonProtocol(options =>
            options.PayloadSerializerOptions.Converters.Add(
                new JsonStringEnumConverter(allowIntegerValues: false)));

        services.AddQuartz(options =>
        {
            var deliveryJob = new JobKey(nameof(NotificationDeliveryJob));
            options.AddJob<NotificationDeliveryJob>(job => job.WithIdentity(deliveryJob));
            options.AddTrigger(trigger => trigger
                .ForJob(deliveryJob)
                .WithIdentity("notification-delivery-trigger")
                .StartNow()
                .WithSimpleSchedule(schedule => schedule
                    .WithIntervalInSeconds(2)
                    .RepeatForever()));

            var cleanupJob = new JobKey(nameof(ExpiredInvitationsCleanupJob));
            options.AddJob<ExpiredInvitationsCleanupJob>(job => job.WithIdentity(cleanupJob));
            options.AddTrigger(trigger => trigger
                .ForJob(cleanupJob)
                .WithIdentity("expired-invitations-cleanup-trigger")
                .StartNow()
                .WithSimpleSchedule(schedule => schedule
                    .WithIntervalInMinutes(1)
                    .RepeatForever()));
        });

        services.AddQuartzHostedService(options => options.WaitForJobsToComplete = true);

        return services;
    }
}
