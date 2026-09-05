// Package handlers: gateway_handler.go is the core of the gateway. By the
// time a request reaches ServeHTTP here, middleware.RequireKeycloakAuth has
// already verified the caller's JWT against Keycloak's JWKS — this handler's
// only jobs are: (1) attach trusted identity headers derived from the
// *verified* token claims, (2) strip anything the client sent that could be
// used to spoof identity, and (3) forward the request to the backend.
package handlers

import (
	"log/slog"
	"net/http"
	"net/http/httputil"
	"net/url"
	"strings"
	"time"

	"authgateway/internal/middleware"
)

// GatewayConfig controls how requests are forwarded to the backend.
type GatewayConfig struct {
	// BackendURL is the base URL of the internal service this gateway fronts,
	// e.g. "http://backend.internal:9000". Required.
	BackendURL string

	// ForwardOriginalToken, if true, also forwards the client's original
	// Authorization header to the backend (in case it wants to independently
	// verify the JWT). If false (recommended default), the gateway strips it
	// and the backend trusts only the X-User-* headers set below, since the
	// backend sits on a private network reachable only through this gateway.
	ForwardOriginalToken bool

	// ProxyTimeout bounds how long the gateway waits for the backend.
	ProxyTimeout time.Duration
}

// NewGatewayProxy builds a reverse proxy handler. It must be mounted behind
// middleware.RequireKeycloakAuth (and optionally middleware.RequireRealmRole)
// so that claims are already present in the request context.
func NewGatewayProxy(cfg GatewayConfig) (http.Handler, error) {
	target, err := url.Parse(cfg.BackendURL)
	if err != nil {
		return nil, err
	}

	proxy := httputil.NewSingleHostReverseProxy(target)

	originalDirector := proxy.Director
	proxy.Director = func(r *http.Request) {
		originalDirector(r) // rewrites scheme/host/path to point at `target`

		claims, ok := middleware.KeycloakClaimsFromContext(r.Context())
		if !ok {
			// RequireKeycloakAuth should make this unreachable; fail closed
			// rather than forward an unauthenticated request.
			r.URL.Host = ""
			return
		}

		// Strip anything the client sent under these names so it cannot
		// spoof identity — only values derived from the verified token
		// claims are trusted from this point on.
		r.Header.Del("X-User-Id")
		r.Header.Del("X-User-Email")
		r.Header.Del("X-User-Username")
		r.Header.Del("X-User-Roles")

		r.Header.Set("X-User-Id", claims.Subject)
		r.Header.Set("X-User-Email", claims.Email)
		r.Header.Set("X-User-Username", claims.PreferredUsername)
		r.Header.Set("X-User-Roles", strings.Join(claims.RealmAccess.Roles, ","))

		if !cfg.ForwardOriginalToken {
			r.Header.Del("Authorization")
		}

		// Never trust client-supplied forwarding headers for the hop to the
		// backend; set our own so the backend sees the true chain.
		r.Header.Set("X-Forwarded-Host", r.Host)
		r.Header.Set("X-Forwarded-Proto", "https")
	}

	proxy.ErrorHandler = func(w http.ResponseWriter, r *http.Request, err error) {
		slog.Error("gateway proxy error", "error", err, "path", r.URL.Path)
		writeError(w, http.StatusBadGateway, "upstream service unavailable")
	}

	// ModifyResponse strips headers the backend might set that shouldn't leak
	// implementation details (e.g. a framework's Server header) to clients.
	proxy.ModifyResponse = func(resp *http.Response) error {
		resp.Header.Del("Server")
		resp.Header.Del("X-Powered-By")
		return nil
	}

	if cfg.ProxyTimeout <= 0 {
		cfg.ProxyTimeout = 15 * time.Second
	}

	return http.TimeoutHandler(proxy, cfg.ProxyTimeout, `{"error":"upstream timeout"}`), nil
}
