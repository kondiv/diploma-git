using DiplomaGit.Application.Exceptions;
using DiplomaGit.Application.Styles.Contracts;
using DiplomaGit.Domain.Styles;

namespace DiplomaGit.Application.Styles;

public interface IStylesService
{
    Task<GetStylesResponse> GetStylesAsync(Guid documentId, Guid requestingUserId, CancellationToken ct);
    Task<StyleDetailsResponse> GetStyleAsync(Guid documentId, Guid styleId, Guid requestingUserId, CancellationToken ct);
    Task<CreateStyleResponse> CreateStyleAsync(Guid documentId, Guid requestingUserId, CreateStyleRequest request, CancellationToken ct);
    Task<UpdateStyleResponse> UpdateStyleAsync(Guid documentId, Guid styleId, Guid requestingUserId, UpdateStyleRequest request, CancellationToken ct);
    Task DeleteStyleAsync(Guid documentId, Guid styleId, Guid requestingUserId, CancellationToken ct);
}

public sealed class StylesService(
    IStyleRepository styleRepository,
    IDocumentAccessContextProvider documentAccessContextProvider) : IStylesService
{
    public async Task<GetStylesResponse> GetStylesAsync(Guid documentId, Guid requestingUserId, CancellationToken ct)
    {
        await EnsureDocumentAccessAsync(documentId, requestingUserId, ct);

        var styles = await styleRepository.GetAvailableForDocumentAsync(documentId, requestingUserId, ct);

        return new GetStylesResponse
        {
            Styles = styles.Select(s => s.ToListItemResponse()).ToList()
        };
    }

    public async Task<StyleDetailsResponse> GetStyleAsync(
        Guid documentId, Guid styleId, Guid requestingUserId, CancellationToken ct)
    {
        await EnsureDocumentAccessAsync(documentId, requestingUserId, ct);

        var style = await GetStyleOrThrowAsync(styleId, ct);

        return style.ToDetailsResponse();
    }

    public async Task<CreateStyleResponse> CreateStyleAsync(
        Guid documentId, Guid requestingUserId, CreateStyleRequest request, CancellationToken ct)
    {
        var accessContext = await EnsureDocumentAccessAsync(documentId, requestingUserId, ct);

        var config = StyleConfig.Empty.WithPadding(request.Config.Padding);

        // Правило: если документ относится к группе — стиль привязывается
        // к группе (и к создавшему пользователю), а не остаётся "личным".
        var style = Style.Create(request.Name, config, requestingUserId, accessContext.GroupId);

        await styleRepository.AddAsync(style, ct);
        await styleRepository.SaveChangesAsync(ct);

        return style.ToCreateResponse();
    }

    public async Task<UpdateStyleResponse> UpdateStyleAsync(
        Guid documentId, Guid styleId, Guid requestingUserId, UpdateStyleRequest request, CancellationToken ct)
    {
        await EnsureDocumentAccessAsync(documentId, requestingUserId, ct);

        var style = await GetStyleOrThrowAsync(styleId, ct);
        EnsureCanModify(style, requestingUserId);

        style.Rename(request.Name);
        style.UpdateConfig(StyleConfig.Empty.WithPadding(request.Config.Padding));

        await styleRepository.SaveChangesAsync(ct);

        return new UpdateStyleResponse { UpdatedAtUtc = style.UpdatedAtUtc };
    }

    public async Task DeleteStyleAsync(Guid documentId, Guid styleId, Guid requestingUserId, CancellationToken ct)
    {
        await EnsureDocumentAccessAsync(documentId, requestingUserId, ct);

        var style = await GetStyleOrThrowAsync(styleId, ct);
        EnsureCanModify(style, requestingUserId);

        styleRepository.Remove(style);
        await styleRepository.SaveChangesAsync(ct);
    }

    private async Task<Style> GetStyleOrThrowAsync(Guid styleId, CancellationToken ct) =>
        await styleRepository.GetByIdAsync(styleId, ct)
        ?? throw new NotFoundException($"Стиль '{styleId}' не найден.");

    private async Task<DocumentAccessContext> EnsureDocumentAccessAsync(
        Guid documentId, Guid requestingUserId, CancellationToken ct)
    {
        var context = await documentAccessContextProvider.GetAsync(documentId, requestingUserId, ct);

        if (!context.HasAccess)
            throw new ForbiddenAccessException("Недостаточно прав для работы со стилями данного документа.");

        return context;
    }

    private static void EnsureCanModify(Style style, Guid requestingUserId)
    {
        // Личный стиль может менять только владелец.
        // Групповой стиль — доступен всем, у кого есть доступ к документу
        // (проверено выше). При необходимости здесь можно ограничить
        // редактирование ролью GroupRole.Manager/Reviewer.
        if (style.GroupId is null && style.OwnerUserId != requestingUserId)
            throw new ForbiddenAccessException("Изменять личный стиль может только его владелец.");
    }
}