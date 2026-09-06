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

type GatewayConfig struct {
	BackendURL string

	ForwardOriginalToken bool

	ProxyTimeout time.Duration
}

func NewGatewayProxy(cfg GatewayConfig) (http.Handler, error) {
	target, err := url.Parse(cfg.BackendURL)
	if err != nil {
		return nil, err
	}

	proxy := httputil.NewSingleHostReverseProxy(target)

	originalDirector := proxy.Director
	proxy.Director = func(r *http.Request) {

		r.URL.Path = strings.TrimPrefix(r.URL.Path, "/api")
		if r.URL.Path == "" {
			r.URL.Path = "/"
		}

		originalDirector(r)

		claims, ok := middleware.KeycloakClaimsFromContext(r.Context())
		if !ok {

			r.URL.Host = ""
			return
		}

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

		r.Header.Set("X-Forwarded-Host", r.Host)
		r.Header.Set("X-Forwarded-Proto", "https")
	}

	proxy.ErrorHandler = func(w http.ResponseWriter, r *http.Request, err error) {
		slog.Error("gateway proxy error", "error", err, "path", r.URL.Path)
		writeError(w, http.StatusBadGateway, "upstream service unavailable")
	}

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
