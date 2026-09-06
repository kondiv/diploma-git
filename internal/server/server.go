// Package server wires config, middleware, and handlers into a runnable
// http.Server.
package server

import (
	"context"
	"fmt"
	"net/http"
	"time"

	"github.com/go-chi/chi/v5"
	chimw "github.com/go-chi/chi/v5/middleware"
	"github.com/go-chi/cors"

	"authgateway/internal/config"
	"authgateway/internal/handlers"
	"authgateway/internal/middleware"
	"authgateway/internal/security"
)

func New(cfg *config.Config) (*http.Server, error) {
	validator := security.NewKeycloakValidator(cfg.KeycloakJWKSURL, cfg.KeycloakIssuerURL, cfg.KeycloakAudience)

	proxy, err := handlers.NewGatewayProxy(handlers.GatewayConfig{
		BackendURL:           cfg.BackendURL,
		ForwardOriginalToken: cfg.ForwardOriginalToken,
		ProxyTimeout:         cfg.ProxyTimeout,
	})
	if err != nil {
		return nil, fmt.Errorf("build gateway proxy: %w", err)
	}

	limiter := middleware.NewIPRateLimiter(cfg.RateLimitRPS, cfg.RateLimitBurst)

	r := chi.NewRouter()
	r.Use(chimw.RealIP)
	r.Use(middleware.RequestLogger)
	r.Use(chimw.Recoverer)
	r.Use(middleware.SecurityHeaders(cfg.IsProduction()))
	r.Use(cors.Handler(cors.Options{
		AllowedOrigins:   cfg.AllowedOrigins,
		AllowedMethods:   []string{"GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS"},
		AllowedHeaders:   []string{"Authorization", "Content-Type"},
		AllowCredentials: true,
		MaxAge:           300,
	}))

	r.Get("/healthz", func(w http.ResponseWriter, r *http.Request) {
		w.WriteHeader(http.StatusOK)
		_, _ = w.Write([]byte(`{"status":"ok"}`))
	})

	r.Route("/api", func(api chi.Router) {
		api.Use(limiter.Limit)
		api.Use(middleware.RequireKeycloakAuth(validator))
		api.Handle("/*", proxy)

	})

	srv := &http.Server{
		Addr:              ":" + cfg.Port,
		Handler:           r,
		ReadHeaderTimeout: 5 * time.Second,
		ReadTimeout:       15 * time.Second,
		WriteTimeout:      30 * time.Second,
		IdleTimeout:       60 * time.Second,
	}
	return srv, nil
}

// Shutdown gives in-flight requests up to the given timeout to finish before
// the server stops accepting new work — avoids dropping requests mid-flight
// on deploy/restart.
func Shutdown(ctx context.Context, srv *http.Server, timeout time.Duration) error {
	shutdownCtx, cancel := context.WithTimeout(ctx, timeout)
	defer cancel()
	return srv.Shutdown(shutdownCtx)
}
