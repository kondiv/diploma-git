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
    public static partial DocumentResponse ToResponse(Document source);

    public static partial DocumentListItemResponse ToListItemResponse(Document source);

    public static DocumentDetailsResponse ToDetailsResponse(
        Document source,
        DocumentContent content) => new()
    {
        Id = source.Id,
        Title = source.Title,
        StyleId = source.StyleId,
        Content = content
    };
}
