using DiplomaGit.Domain.Groups;
using System.Text.Json.Serialization;

namespace DiplomaGit.Application.Contracts.Invitations.Responses;

public sealed record InvitationResponse(
    Guid Id,
    Guid GroupId,
    string Email,
    Guid? RecipientUserId,
    InvitationStatus Status,
    [property: JsonNumberHandling(JsonNumberHandling.Strict)] int? Lifetime,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    DateTime? ExpiresAtUtc,
    string InvitationUrl);
