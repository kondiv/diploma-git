using DiplomaGit.Notifications;
using DiplomaGit.Users;
using Quartz;

namespace DiplomaGit.BackgroundJobs;

public static class BackgroundJobRegistrationExtensions
{
    public static IServiceCollection AddBackgroundJobs(this IServiceCollection services)
    {
        services.AddQuartz(options =>
        {
            var stateChangeJob = new JobKey(nameof(StateChangeDeliveryJob));
            options.AddJob<StateChangeDeliveryJob>(job => job.WithIdentity(stateChangeJob));
            options.AddTrigger(trigger => trigger.ForJob(stateChangeJob)
                .WithIdentity("state-change-delivery-trigger").StartNow()
                .WithSimpleSchedule(schedule => schedule.WithIntervalInSeconds(1).RepeatForever()));

            var avatarDeletionJob = new JobKey(nameof(AvatarDeletionJob));
            options.AddJob<AvatarDeletionJob>(job => job.WithIdentity(avatarDeletionJob));
            options.AddTrigger(trigger => trigger
                .ForJob(avatarDeletionJob)
                .WithIdentity("avatar-deletion-trigger")
                .StartNow()
                .WithSimpleSchedule(schedule => schedule.WithIntervalInSeconds(5).RepeatForever()));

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
