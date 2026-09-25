using DiplomaGit.Application.Styles.Contracts;
using DiplomaGit.Domain.Styles;

namespace DiplomaGit.Application.Styles;

internal static class StyleMappingExtensions
{
    public static StyleListItemResponse ToListItemResponse(this Style style) =>
        new() { Id = style.Id, Name = style.Name };

    public static StyleDetailsResponse ToDetailsResponse(this Style style) =>
        new()
        {
            Id = style.Id,
            Name = style.Name,
            Config = new StyleConfigDto { Padding = style.Config.Padding }
        };

    public static CreateStyleResponse ToCreateResponse(this Style style) =>
        new()
        {
            Id = style.Id,
            GroupId = style.GroupId,
            Name = style.Name,
            Config = new StyleConfigDto { Padding = style.Config.Padding }
        };
}