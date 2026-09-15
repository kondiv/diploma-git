namespace DiplomaGit.Application.Contracts.Groups.Requests;

public sealed record UpdateMemberDocumentVisibilityRequest
{
    public required bool MembersCanViewDocuments { get; init; }
}
