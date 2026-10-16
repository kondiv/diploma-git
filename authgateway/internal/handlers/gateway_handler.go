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

	ProxyTimeout time.Duration
}

func NewGatewayProxy(cfg GatewayConfig) (http.Handler, error) {
	target, err := url.Parse(cfg.BackendURL)
	if err != nil {
		return nil, err
	}

	proxy := httputil.NewSingleHostReverseProxy(target)

	proxy.Director = nil
	proxy.Rewrite = func(pr *httputil.ProxyRequest) {
		pr.SetURL(target) // Backend uses the same /api/v1/... routes.
		for name := range pr.Out.Header {
			if strings.HasPrefix(strings.ToLower(name), "x-user-") {
				delete(pr.Out.Header, name)
			}
		}
		// Restore the validated header after hop-by-hop headers are removed,
		// including when the client sends Connection: Authorization.
		pr.Out.Header.Set("Authorization", pr.In.Header.Get("Authorization"))
		pr.SetXForwarded()
	}

	proxy.ErrorHandler = func(w http.ResponseWriter, r *http.Request, err error) {
		// Transport errors can contain request data. Never log them verbatim.
		slog.Error("gateway proxy error")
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

	protected := http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		if _, ok := middleware.KeycloakClaimsFromContext(r.Context()); !ok {
			writeError(w, http.StatusUnauthorized, "authentication required")
			return
		}
		proxy.ServeHTTP(w, r)
	})
	timed := http.TimeoutHandler(protected, cfg.ProxyTimeout, `{"error":"upstream timeout"}`)
	return http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		if r.URL.Path == "/api/v1/notifications/hub" && strings.EqualFold(r.Header.Get("Upgrade"), "websocket") {
			protected.ServeHTTP(w, r)
			return
		}
		timed.ServeHTTP(w, r)
	}), nil
}
