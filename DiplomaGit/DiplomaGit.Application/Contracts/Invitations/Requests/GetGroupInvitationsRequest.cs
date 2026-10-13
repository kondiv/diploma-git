namespace DiplomaGit.Application.Contracts.Invitations.Requests;

public sealed record GetGroupInvitationsRequest
{
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}
