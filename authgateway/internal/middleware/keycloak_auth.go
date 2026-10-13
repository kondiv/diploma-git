package middleware

import (
	"context"
	"encoding/json"
	"net/http"
	"strings"

	"authgateway/internal/security"
)

type kcContextKey string

const keycloakClaimsKey kcContextKey = "keycloak_claims"

func RequireKeycloakAuth(validator *security.KeycloakValidator) func(http.Handler) http.Handler {
	return func(next http.Handler) http.Handler {
		return http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
			if len(r.Header.Values("Authorization")) != 1 {
				unauthorized(w, "missing or malformed Authorization header")
				return
			}
			header := r.Header.Get("Authorization")
			const prefix = "Bearer "
			if !strings.HasPrefix(header, prefix) {
				unauthorized(w, "missing or malformed Authorization header")
				return
			}
			rawToken := strings.TrimPrefix(header, prefix)

			claims, err := validator.ParseAccessToken(rawToken)
			if err != nil || claims == nil || strings.TrimSpace(claims.Subject) == "" {
				unauthorized(w, "invalid or expired access token")
				return
			}

			ctx := context.WithValue(r.Context(), keycloakClaimsKey, claims)
			next.ServeHTTP(w, r.WithContext(ctx))
		})
	}
}

func RequireRealmRole(role string) func(http.Handler) http.Handler {
	return func(next http.Handler) http.Handler {
		return http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
			claims, ok := KeycloakClaimsFromContext(r.Context())
			if !ok || claims == nil {
				unauthorized(w, "authentication required")
				return
			}
			if !claims.HasRealmRole("admin") && !claims.HasRealmRole(role) {
				w.Header().Set("Content-Type", "application/json; charset=utf-8")
				w.WriteHeader(http.StatusForbidden)
				_ = json.NewEncoder(w).Encode(map[string]string{"error": "insufficient permissions"})
				return
			}
			next.ServeHTTP(w, r)
		})
	}
}

func KeycloakClaimsFromContext(ctx context.Context) (*security.KeycloakClaims, bool) {
	claims, ok := ctx.Value(keycloakClaimsKey).(*security.KeycloakClaims)
	return claims, ok
}

func unauthorized(w http.ResponseWriter, message string) {
	w.Header().Set("Content-Type", "application/json; charset=utf-8")
	w.Header().Set("WWW-Authenticate", `Bearer error="invalid_token"`)
	w.WriteHeader(http.StatusUnauthorized)
	_ = json.NewEncoder(w).Encode(map[string]string{"error": message})
}
