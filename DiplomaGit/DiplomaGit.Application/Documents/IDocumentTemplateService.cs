using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using ErrorOr;

namespace DiplomaGit.Application.Documents;

public interface IDocumentTemplateService
{
    Task<ErrorOr<IReadOnlyCollection<DocumentTemplateResponse>>> ListAsync(Guid? groupId, CancellationToken cancellationToken = default);
    Task<ErrorOr<DocumentTemplateResponse>> CreateAsync(Guid? groupId, SaveDocumentTemplateRequest request, CancellationToken cancellationToken = default);
    Task<ErrorOr<DocumentTemplateResponse>> UpdateAsync(Guid templateId, SaveDocumentTemplateRequest request, CancellationToken cancellationToken = default);
}
