using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;
using Riok.Mapperly.Abstractions;

namespace DiplomaGit.Application.Documents;

[Mapper(
    AutoUserMappings = false,
    RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public static partial class DocumentMapper
{
    public static partial DocumentTemplateResponse ToTemplateResponse(DocumentTemplate source);
    public static partial DocumentResponse ToResponse(Document source);

    public static partial DocumentListItemResponse ToListItemResponse(Document source);

    public static DocumentStyleResponse ToStyleResponse(DocumentStyle source) => new()
    {
        Id = source.Id,
        Name = source.Name,
        CreatedByUserId = source.CreatedByUserId,
        GroupId = source.GroupId,
        IsSystem = source.IsSystem,
        Definition = source.Definition
    };

    public static DocumentDetailsResponse ToDetailsResponse(
        Document source,
        DocumentContent content,
        string commitSha,
        DocumentStyleResponse? style = null) => new()
        {
            Id = source.Id,
            Title = source.Title,
            CommitSha = commitSha,
            StyleId = source.StyleId,
            Style = style,
            Content = content
        };
}
