using System.Text.Json;
using DiplomaGit.Application.Contracts.Groups.Requests;
using DiplomaGit.Application.Groups.Validation;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Groups;

public sealed class GroupSettingsRequestTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Theory]
    [InlineData("{\"membersCanViewDocuments\":true}", true)]
    [InlineData("{\"membersCanViewDocuments\":false}", false)]
    public void BooleanValuesAreValid(string json, bool expected)
    {
        // Arrange
        var validator = new UpdateGroupSettingsRequestValidator();

        // Act
        var request = JsonSerializer.Deserialize<UpdateGroupSettingsRequest>(json, JsonOptions)!;
        var result = validator.Validate(request);

        // Assert
        Assert.True(result.IsValid);
        Assert.Equal(expected, request.MembersCanViewDocuments);
    }

    [Fact]
    public void EmptyPatchIsInvalid()
    {
        // Arrange
        var validator = new UpdateGroupSettingsRequestValidator();
        var request = JsonSerializer.Deserialize<UpdateGroupSettingsRequest>("{}")!;

        // Act
        var result = validator.Validate(request);

        // Assert
        Assert.Null(request.MembersCanViewDocuments);
        Assert.Contains(result.Errors, error => error.ErrorCode == "Groups.Settings");
    }

    [Theory]
    [InlineData("{\"membersCanViewDocuments\":null}")]
    [InlineData("{\"membersCanViewDocuments\":\"true\"}")]
    [InlineData("{\"membersCanViewDocuments\":1}")]
    [InlineData("{\"unknownSetting\":true}")]
    [InlineData("{\"membersCanViewDocuments\":true,\"unknownSetting\":false}")]
    public void InvalidFieldsAreRejectedDuringBinding(string json)
    {
        // Arrange
        // JSON options match the web model binding defaults.

        // Act
        var exception = Record.Exception(() =>
            JsonSerializer.Deserialize<UpdateGroupSettingsRequest>(json, JsonOptions));

        // Assert
        Assert.IsType<JsonException>(exception);
    }
}
