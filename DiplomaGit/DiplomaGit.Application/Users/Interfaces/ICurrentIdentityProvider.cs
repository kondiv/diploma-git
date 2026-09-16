using DiplomaGit.Application.Users.Models;
using ErrorOr;

namespace DiplomaGit.Application.Users.Interfaces;

public interface ICurrentIdentityProvider
{
    ErrorOr<ExternalIdentity> GetCurrent();
}
