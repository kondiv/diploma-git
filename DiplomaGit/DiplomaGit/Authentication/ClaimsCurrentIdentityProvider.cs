using System.Security.Claims;
using DiplomaGit.Application.Users.Errors;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Application.Users.Models;
using ErrorOr;

namespace DiplomaGit.Authentication;

public sealed class ClaimsCurrentIdentityProvider(IHttpContextAccessor httpContextAccessor)
    : ICurrentIdentityProvider
{
    public ErrorOr<ExternalIdentity> GetCurrent()
    {
        var principal = httpContextAccessor.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true)
            return UserErrors.Unauthenticated;

        var issuer = GetRequiredClaim(principal, "iss");
        if (issuer.IsError)
            return issuer.Errors;

        var subject = GetRequiredClaim(principal, "sub");
        if (subject.IsError)
            return subject.Errors;

        var username = GetRequiredClaim(principal, "preferred_username");
        if (username.IsError)
            return username.Errors;

        var verificationClaims = principal.FindAll("email_verified").ToArray();
        var isEmailVerified = false;
        if (verificationClaims.Length > 1 || verificationClaims.Length == 1
            && !bool.TryParse(verificationClaims[0].Value, out isEmailVerified))
            return UserErrors.InvalidEmailVerifiedClaim;

        var email = principal.FindFirst("email")?.Value;
        return new ExternalIdentity(
            issuer.Value,
            subject.Value,
            username.Value,
            string.IsNullOrWhiteSpace(email) ? null : email,
            isEmailVerified);
    }

    private static ErrorOr<string> GetRequiredClaim(ClaimsPrincipal principal, string claimType)
    {
        var claims = principal.FindAll(claimType).ToArray();
        return claims.Length == 1 && !string.IsNullOrWhiteSpace(claims[0].Value)
            ? claims[0].Value
            : UserErrors.MissingIdentityClaim(claimType);
    }
}
