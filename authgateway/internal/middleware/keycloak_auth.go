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
			// Browser WebSocket API cannot supply Authorization. Only the notifications
			// endpoint accepts a query token; it still undergoes the same JWT validation.
			if r.Method == http.MethodGet && r.URL.Path == "/api/v1/notifications/hub" && len(r.Header.Values("Authorization")) == 0 {
				tokens := r.URL.Query()["access_token"]
				if len(tokens) == 1 && tokens[0] != "" {
					r.Header.Set("Authorization", "Bearer "+tokens[0])
				}
			}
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
			if r.URL.Path == "/api/v1/notifications/hub" {
				query := r.URL.Query()
				query.Del("access_token")
				r.URL.RawQuery = query.Encode()
			}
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
