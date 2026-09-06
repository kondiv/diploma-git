package security

import (
	"errors"
	"fmt"

	"github.com/golang-jwt/jwt/v5"
)

var ErrInvalidToken = errors.New("security: invalid or expired token")

type KeycloakClaims struct {
	Subject           string `json:"sub"`
	Email             string `json:"email"`
	EmailVerified     bool   `json:"email_verified"`
	PreferredUsername string `json:"preferred_username"`
	Azp               string `json:"azp"` // authorized party (client id that requested the token)
	RealmAccess       struct {
		Roles []string `json:"roles"`
	} `json:"realm_access"`
	ResourceAccess map[string]struct {
		Roles []string `json:"roles"`
	} `json:"resource_access"`
	jwt.RegisteredClaims
}

func (c *KeycloakClaims) HasRealmRole(role string) bool {
	for _, r := range c.RealmAccess.Roles {
		if r == role {
			return true
		}
	}
	return false
}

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

type KeycloakValidator struct {
	jwks             *JWKSCache
	expectedIssuer   string
	expectedAudience string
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
