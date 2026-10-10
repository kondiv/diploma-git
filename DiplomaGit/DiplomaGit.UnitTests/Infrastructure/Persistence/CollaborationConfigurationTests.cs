using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Notifications;
using DiplomaGit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace DiplomaGit.UnitTests.Infrastructure.Persistence;

public sealed class CollaborationConfigurationTests
{
    [Fact]
    public void ModelAndMigrationAgreeOnIndexesConstraintsAndConcurrency()
    {
        // Arrange
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=model-test;Username=test;Password=test").Options);

        // Act
        var invitation = db.Model.FindEntityType(typeof(GroupInvitation))!;
        var notification = db.Model.FindEntityType(typeof(Notification))!;
        var pendingIndex = invitation.GetIndexes().Single(x => x.GetDatabaseName() == "ux_group_invitations_pending_email");
        var script = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "MigrationScripts", "20261005_000521_invitations_and_notifications.sql"));
        var lifetime = invitation.FindProperty(nameof(GroupInvitation.Lifetime))!;
        var designModel = db.GetService<Microsoft.EntityFrameworkCore.Metadata.IDesignTimeModel>().Model;

        // Assert
        Assert.True(pendingIndex.IsUnique);
        Assert.Equal("status = 'Pending'", pendingIndex.GetFilter());
        Assert.Equal([nameof(GroupInvitation.GroupId), nameof(GroupInvitation.NormalizedEmail)], pendingIndex.Properties.Select(x => x.Name).ToArray());
        foreach (var entity in new[] { invitation, notification })
        {
            var version = entity.FindProperty("xmin")!;
            Assert.True(version.IsConcurrencyToken);
            Assert.Equal(ValueGenerated.OnAddOrUpdate, version.ValueGenerated);
            Assert.Equal("xmin", version.GetColumnName());
        }
        Assert.Equal(typeof(int?), lifetime.ClrType);
        Assert.True(lifetime.IsNullable);
        Assert.DoesNotContain(designModel.FindEntityType(typeof(GroupInvitation))!.GetCheckConstraints(),
            constraint => constraint.Name == "ck_group_invitations_status");
        Assert.DoesNotContain(designModel.FindEntityType(typeof(Group))!.GetCheckConstraints(),
            constraint => constraint.Name == "ck_groups_status");
        Assert.DoesNotContain(designModel.FindEntityType(typeof(GroupMember))!.GetCheckConstraints(),
            constraint => constraint.Name == "ck_group_members_role");
        foreach (var entity in new[] { designModel.FindEntityType(typeof(GroupInvitation))!, designModel.FindEntityType(typeof(Notification))! })
        {
            Assert.Contains($"CREATE TABLE {entity.GetTableName()}", script, StringComparison.Ordinal);
            foreach (var constraint in entity.GetCheckConstraints()) Assert.Contains(constraint.Sql, script, StringComparison.Ordinal);
            foreach (var index in entity.GetIndexes()) Assert.Contains(index.GetDatabaseName()!, script, StringComparison.Ordinal);
            foreach (var foreignKey in entity.GetForeignKeys()) Assert.Contains(foreignKey.GetConstraintName()!, script, StringComparison.Ordinal);
        }
    }
}
