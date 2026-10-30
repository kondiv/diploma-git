// Package config loads and validates application configuration from environment
// variables. No secret ever has a hardcoded fallback value in code: if a
// required secret is missing, the application refuses to start.
package config

import (
	"fmt"
	"math"
	"os"
	"strconv"
	"strings"
	"time"
)

type Config struct {
	Env  string // "development" | "production"
	Port string

	// Keycloak: this gateway is a resource server, not an identity provider.
	// Keycloak owns registration/login/MFA/password policy; the gateway only
	// verifies the tokens Keycloak issues.
	KeycloakIssuerURL string // e.g. https://auth.example.com/realms/myrealm
	KeycloakJWKSURL   string // derived from KeycloakIssuerURL unless overridden
	KeycloakAudience  string // Keycloak client ID this gateway expects tokens for (aud claim only)

	// BackendURL is the internal service this gateway proxies authenticated
	// requests to.
	BackendURL   string
	ProxyTimeout time.Duration

	AllowedOrigins []string

	RateLimitRPS   float64
	RateLimitBurst int
}

func Load() (*Config, error) {
	cfg := &Config{
		Env:  getEnv("APP_ENV", "development"),
		Port: getEnv("PORT", "8080"),
	}

	cfg.KeycloakIssuerURL = os.Getenv("KEYCLOAK_ISSUER_URL")
	if cfg.KeycloakIssuerURL == "" {
		return nil, fmt.Errorf("KEYCLOAK_ISSUER_URL is required, e.g. https://auth.example.com/realms/myrealm")
	}
	cfg.KeycloakIssuerURL = strings.TrimRight(cfg.KeycloakIssuerURL, "/")

	cfg.KeycloakJWKSURL = os.Getenv("KEYCLOAK_JWKS_URL")
	if cfg.KeycloakJWKSURL == "" {
		cfg.KeycloakJWKSURL = cfg.KeycloakIssuerURL + "/protocol/openid-connect/certs"
	}

	cfg.KeycloakAudience = os.Getenv("KEYCLOAK_AUDIENCE")
	if cfg.KeycloakAudience == "" {
		return nil, fmt.Errorf("KEYCLOAK_AUDIENCE is required (the Keycloak client ID this gateway expects tokens for)")
	}

	cfg.BackendURL = os.Getenv("BACKEND_URL")
	if cfg.BackendURL == "" {
		return nil, fmt.Errorf("BACKEND_URL is required, e.g. http://backend.internal:9000")
	}

	proxyTimeoutSec, err := strconv.Atoi(getEnv("PROXY_TIMEOUT_SECONDS", "15"))
	if err != nil {
		return nil, fmt.Errorf("invalid PROXY_TIMEOUT_SECONDS: %w", err)
	}
	cfg.ProxyTimeout = time.Duration(proxyTimeoutSec) * time.Second

	origins := getEnv("ALLOWED_ORIGINS", "")
	if origins != "" {
		for _, o := range strings.Split(origins, ",") {
			cfg.AllowedOrigins = append(cfg.AllowedOrigins, strings.TrimSpace(o))
		}
	}

	rps, err := strconv.ParseFloat(getEnv("RATE_LIMIT_RPS", "10"), 64)
	if err != nil {
		return nil, fmt.Errorf("invalid RATE_LIMIT_RPS: %w", err)
	}
	if rps <= 0 || math.IsNaN(rps) || math.IsInf(rps, 0) {
		return nil, fmt.Errorf("RATE_LIMIT_RPS must be a finite positive number")
	}
	cfg.RateLimitRPS = rps

	burst, err := strconv.Atoi(getEnv("RATE_LIMIT_BURST", "30"))
	if err != nil {
		return nil, fmt.Errorf("invalid RATE_LIMIT_BURST: %w", err)
	}
	if burst <= 0 {
		return nil, fmt.Errorf("RATE_LIMIT_BURST must be positive")
	}
	cfg.RateLimitBurst = burst

	if cfg.Env == "production" && len(cfg.AllowedOrigins) == 0 {
		return nil, fmt.Errorf("ALLOWED_ORIGINS must be set explicitly in production")
	}

	return cfg, nil
}

func (c *Config) IsProduction() bool {
	return c.Env == "production"
}

func getEnv(key, fallback string) string {
	if v, ok := os.LookupEnv(key); ok && v != "" {
		return v
	}
	return fallback
}
