using DiplomaGit.Domain.Users;
using DiplomaGit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace DiplomaGit.UnitTests.Infrastructure.Persistence;

public sealed class UserConfigurationTests
{
    [Fact]
    public void UserUsesPostgreSqlXminForOptimisticConcurrency()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=model-test;Username=test;Password=test")
            .Options;
        using var dbContext = new AppDbContext(options);

        // Act
        var entityType = dbContext.Model.FindEntityType(typeof(User));
        var versionProperty = entityType?.FindProperty("Version");

        // Assert
        Assert.NotNull(versionProperty);
        Assert.Equal("xmin", versionProperty.GetColumnName());
        Assert.True(versionProperty.IsConcurrencyToken);
        Assert.Equal(ValueGenerated.OnAddOrUpdate, versionProperty.ValueGenerated);
        Assert.Equal(typeof(uint), versionProperty.ClrType);
    }
}
