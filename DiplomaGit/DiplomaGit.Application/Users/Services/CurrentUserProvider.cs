using DiplomaGit.Application.Common.Errors;
using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Domain.Users;
using ErrorOr;

namespace DiplomaGit.Application.Users.Services;

public sealed class CurrentUserProvider(
    ICurrentIdentityProvider identityProvider,
    IUserRepository userRepository,
    IUnitOfWork unitOfWork) : ICurrentUserProvider
{
    private Task<ErrorOr<User>>? _cachedUser;

    public Task<ErrorOr<User>> GetAsync(CancellationToken cancellationToken = default) =>
        _cachedUser ??= ResolveAsync(cancellationToken);

    private async Task<ErrorOr<User>> ResolveAsync(CancellationToken cancellationToken)
    {
        var identityResult = identityProvider.GetCurrent();
        if (identityResult.IsError)
            return identityResult.Errors;

        var identity = identityResult.Value;
        var validationErrors = UserInputValidator.Validate(identity);
        if (validationErrors.Count > 0)
            return validationErrors;

        var user = await userRepository.GetByIdentityAsync(
            identity.Issuer,
            identity.Subject,
            trackChanges: true,
            cancellationToken);

        if (user is not null)
        {
            if (!user.SynchronizeIdentity(identity.Username, identity.Email, identity.EmailVerified))
                return user;

            var synchronizationResult = await unitOfWork.SaveChangesAsync(cancellationToken);
            return synchronizationResult.IsError
                ? synchronizationResult.Errors
                : user;
        }

        user = User.Create(
            identity.Issuer,
            identity.Subject,
            identity.Username,
            identity.Username,
            identity.Email,
            identity.EmailVerified);

        userRepository.Add(user);
        var creationResult = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (!creationResult.IsError)
            return user;

        if (creationResult.FirstError.Code != PersistenceErrors.UserProfileAlreadyExists.Code)
            return creationResult.Errors;

        unitOfWork.ClearTrackedChanges();

        var concurrentlyCreatedUser = await userRepository.GetByIdentityAsync(
            identity.Issuer,
            identity.Subject,
            trackChanges: true,
            cancellationToken);

        if (concurrentlyCreatedUser is null)
            return creationResult.Errors;

        if (!concurrentlyCreatedUser.SynchronizeIdentity(
                identity.Username,
                identity.Email,
                identity.EmailVerified))
        {
            return concurrentlyCreatedUser;
        }

        var identitySynchronizationResult = await unitOfWork.SaveChangesAsync(cancellationToken);
        return identitySynchronizationResult.IsError
            ? identitySynchronizationResult.Errors
            : concurrentlyCreatedUser;
    }
}
