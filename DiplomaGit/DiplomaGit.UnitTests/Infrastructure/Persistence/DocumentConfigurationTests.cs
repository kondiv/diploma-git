using DiplomaGit.Domain.Documents;
using DiplomaGit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace DiplomaGit.UnitTests.Infrastructure.Persistence;

public sealed class DocumentConfigurationTests
{
    [Fact]
    public void ModelMapsDocumentToTemplateToStyle()
    {
        using var context = CreateDbContext();
        var document = context.Model.FindEntityType(typeof(Document))!;
        var template = context.Model.FindEntityType(typeof(DocumentTemplate))!;
        var style = context.Model.FindEntityType(typeof(DocumentStyle))!;
        var comment = context.Model.FindEntityType(typeof(DocumentComment))!;

        Assert.Equal("text", document.FindProperty(nameof(Document.StorageKey))!.GetColumnType());
        Assert.Equal("jsonb", document.FindProperty(nameof(Document.ContentJson))!.GetColumnType());
        Assert.Equal("jsonb", template.FindProperty(nameof(DocumentTemplate.StructureJson))!.GetColumnType());
        Assert.Equal("jsonb", style.FindProperty(nameof(DocumentStyle.FormattingJson))!.GetColumnType());
        Assert.Null(template.FindProperty(nameof(DocumentTemplate.IsSystem)));
        Assert.Null(style.FindProperty(nameof(DocumentStyle.IsSystem)));
        Assert.Equal("deleted_at_utc", comment.FindProperty(nameof(DocumentComment.DeletedAtUtc))!.GetColumnName());

        var templateReference = Assert.Single(document.GetForeignKeys(),
            fk => fk.PrincipalEntityType == template);
        Assert.Equal(nameof(Document.TemplateId), Assert.Single(templateReference.Properties).Name);
        Assert.Equal(DeleteBehavior.Restrict, templateReference.DeleteBehavior);
        var styleReference = Assert.Single(template.GetForeignKeys(),
            fk => fk.PrincipalEntityType == style);
        Assert.Equal(nameof(DocumentTemplate.StyleId), Assert.Single(styleReference.Properties).Name);
        Assert.Equal(DeleteBehavior.Restrict, styleReference.DeleteBehavior);
        Assert.Contains(template.GetForeignKeys(), fk => fk.PrincipalEntityType.ClrType.Name == "Group" &&
            Assert.Single(fk.Properties).Name == nameof(DocumentTemplate.GroupId));
        Assert.True(Assert.Single(document.GetIndexes(), index =>
            index.GetDatabaseName() == "ux_documents_storage_key").IsUnique);
    }

    [Theory]
    [InlineData(typeof(Document))]
    [InlineData(typeof(DocumentTemplate))]
    [InlineData(typeof(DocumentStyle))]
    [InlineData(typeof(DocumentShareLink))]
    [InlineData(typeof(DocumentUserAccess))]
    public void MetadataUsesPostgreSqlConcurrencyToken(Type entity)
    {
        using var context = CreateDbContext();
        var version = context.Model.FindEntityType(entity)?.FindProperty("Version");
        Assert.NotNull(version);
        Assert.Equal("xmin", version.GetColumnName());
        Assert.True(version.IsConcurrencyToken);
        Assert.Equal(ValueGenerated.OnAddOrUpdate, version.ValueGenerated);
    }

    [Fact]
    public void MigrationContainsConfiguredConstraintsAndIndexes()
    {
        using var context = CreateDbContext();
        var model = context.GetService<IDesignTimeModel>().Model;
        var sql = string.Join(
            Environment.NewLine,
            Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "MigrationScripts"), "*.sql")
                .OrderBy(path => path)
                .Select(File.ReadAllText));

        foreach (var type in new[]
                 {
                     typeof(Document),
                     typeof(DocumentTemplate),
                     typeof(DocumentStyle),
                     typeof(DocumentShareLink),
                     typeof(DocumentUserAccess),
                     typeof(DocumentComment)
                 })
        {
            var entity = model.FindEntityType(type)!;
            foreach (var constraint in entity.GetCheckConstraints())
                Assert.Contains(constraint.Name!, sql);
            foreach (var foreignKey in entity.GetForeignKeys())
                Assert.Contains(foreignKey.GetConstraintName()!, sql);
            foreach (var index in entity.GetIndexes())
                Assert.Contains(index.GetDatabaseName()!, sql);
        }
    }

    private static AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=model-test;Username=test;Password=test").Options;
        return new AppDbContext(options);
    }
}
