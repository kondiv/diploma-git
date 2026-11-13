using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace DiplomaGit.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public DbSet<Group> Groups => Set<Group>();

    public DbSet<StateChange> StateChanges => Set<StateChange>();

    public DbSet<Document> Documents => Set<Document>();

    public DbSet<DocumentComment> DocumentComments => Set<DocumentComment>();
    public DbSet<DocumentCommentReply> DocumentCommentReplies => Set<DocumentCommentReply>();

    public DbSet<DocumentUserAccess> DocumentUserAccesses => Set<DocumentUserAccess>();

    public DbSet<DocumentShareLink> DocumentShareLinks => Set<DocumentShareLink>();

    public DbSet<DocumentTemplate> DocumentTemplates => Set<DocumentTemplate>();

    public DbSet<DocumentStyle> DocumentStyles => Set<DocumentStyle>();

    public DbSet<GroupMember> GroupMembers => Set<GroupMember>();

    public DbSet<User> Users => Set<User>();

    public DbSet<PendingAvatarDeletion> PendingAvatarDeletions => Set<PendingAvatarDeletion>();

    public DbSet<GroupInvitation> GroupInvitations => Set<GroupInvitation>();

    public DbSet<Domain.Notifications.Notification> Notifications => Set<DiplomaGit.Domain.Notifications.Notification>();

    public AppDbContext(
        DbContextOptions<AppDbContext> options)
        : base(options)
    {

    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        SaveChangesAsync(true, cancellationToken);

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var changes = await StateChangeCapture.CaptureAsync(this, cancellationToken);
        StateChanges.AddRange(changes);
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch
        {
            foreach (var change in changes)
                Entry(change).State = EntityState.Detached;
            throw;
        }
    }

}
