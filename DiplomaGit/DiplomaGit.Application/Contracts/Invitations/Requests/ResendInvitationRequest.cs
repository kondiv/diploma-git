using DiplomaGit.Domain.Groups;
using System.Text.Json.Serialization;

namespace DiplomaGit.Application.Contracts.Invitations.Requests;

public sealed record ResendInvitationRequest(
    [property: JsonNumberHandling(JsonNumberHandling.Strict)]
    int? Lifetime = GroupInvitation.DefaultLifetimeDays);
