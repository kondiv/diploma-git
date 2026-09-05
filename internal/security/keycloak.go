package security

import (
	"errors"
	"fmt"

	"github.com/golang-jwt/jwt/v5"
)

// ErrInvalidToken is returned for any token that fails signature, issuer,
// expiry, or audience verification. Handlers should map this to HTTP 401
// without echoing the underlying detail to the client.
var ErrInvalidToken = errors.New("security: invalid or expired token")

// KeycloakClaims maps the subset of a Keycloak access token we rely on.
// Keycloak puts realm-level roles under realm_access.roles and per-client
// roles under resource_access.<client>.roles.
type KeycloakClaims struct {
	Subject           string                     `json:"sub"`
	Email             string                     `json:"email"`
	EmailVerified     bool                       `json:"email_verified"`
	PreferredUsername string                     `json:"preferred_username"`
	Azp               string                     `json:"azp"` // authorized party (client id that requested the token)
	RealmAccess       struct {
		Roles []string `json:"roles"`
	} `json:"realm_access"`
	ResourceAccess map[string]struct {
		Roles []string `json:"roles"`
	} `json:"resource_access"`
	jwt.RegisteredClaims
}

// HasRealmRole reports whether the token carries the given realm role.
func (c *KeycloakClaims) HasRealmRole(role string) bool {
	for _, r := range c.RealmAccess.Roles {
		if r == role {
			return true
		}
	}
	return false
}

// HasClientRole reports whether the token carries `role` for the given
// Keycloak client id (resource_access.<client>.roles).
func (c *KeycloakClaims) HasClientRole(client, role string) bool {
	ra, ok := c.ResourceAccess[client]
	if !ok {
		return false
	}
	for _, r := range ra.Roles {
		if r == role {
			return true
		}
	}
	return false
}

// KeycloakValidator verifies access tokens issued by a specific Keycloak
// realm: correct signature (RS256, verified against the realm's published
// JWKS), correct issuer, not expired, and — when configured — issued for the
// expected client (audience/azp check). This is what makes the gateway a
// resource server rather than a trusted-by-default relay.
type KeycloakValidator struct {
	jwks             *JWKSCache
	expectedIssuer   string
	expectedAudience string // Keycloak client ID this gateway expects tokens for; "" disables the check
}

func NewKeycloakValidator(jwksURL, expectedIssuer, expectedAudience string) *KeycloakValidator {
	return &KeycloakValidator{
		jwks:             NewJWKSCache(jwksURL),
		expectedIssuer:   expectedIssuer,
		expectedAudience: expectedAudience,
	}
}

func (v *KeycloakValidator) ParseAccessToken(tokenStr string) (*KeycloakClaims, error) {
	claims := &KeycloakClaims{}

	token, err := jwt.ParseWithClaims(tokenStr, claims, func(t *jwt.Token) (interface{}, error) {
		// Pin the expected algorithm family. Never accept "none" or let the
		// token itself dictate switching to a symmetric algorithm — that is
		// the classic alg-confusion bypass against RS256-issued tokens.
		if _, ok := t.Method.(*jwt.SigningMethodRSA); !ok {
			return nil, fmt.Errorf("unexpected signing method: %v", t.Header["alg"])
		}
		kid, ok := t.Header["kid"].(string)
		if !ok || kid == "" {
			return nil, fmt.Errorf("token missing kid header")
		}
		return v.jwks.Get(kid)
	}, jwt.WithValidMethods([]string{"RS256"}), jwt.WithIssuer(v.expectedIssuer))

	if err != nil || !token.Valid {
		return nil, fmt.Errorf("%w: %v", ErrInvalidToken, err)
	}

	if v.expectedAudience != "" {
		aud, err := claims.GetAudience()
		if err != nil {
			return nil, ErrInvalidToken
		}
		if !contains(aud, v.expectedAudience) && claims.Azp != v.expectedAudience {
			return nil, fmt.Errorf("%w: unexpected audience", ErrInvalidToken)
		}
	}

	return claims, nil
}

func contains(list []string, target string) bool {
	for _, item := range list {
		if item == target {
			return true
		}
	}
	return false
}
