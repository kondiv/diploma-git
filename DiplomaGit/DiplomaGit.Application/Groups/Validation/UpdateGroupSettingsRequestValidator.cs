using DiplomaGit.Application.Contracts.Groups.Requests;
using System.Reflection;
using FluentValidation;

namespace DiplomaGit.Application.Groups.Validation;

public sealed class UpdateGroupSettingsRequestValidator : AbstractValidator<UpdateGroupSettingsRequest>
{
    private static readonly PropertyInfo[] SettingProperties = typeof(UpdateGroupSettingsRequest)
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(property => property.CanRead && property.CanWrite)
        .ToArray();

    public UpdateGroupSettingsRequestValidator()
    {
        RuleFor(request => request)
            .Must(request => SettingProperties.Any(property => property.GetValue(request) != null))
            .WithMessage("Передайте хотя бы одну настройку группы.")
            .WithErrorCode("Groups.Settings");
    }
}
