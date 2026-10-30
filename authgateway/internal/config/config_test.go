package config

import "testing"

func TestRateLimitConfiguration(t *testing.T) {
	t.Setenv("KEYCLOAK_ISSUER_URL", "https://issuer.test/realms/test")
	t.Setenv("KEYCLOAK_AUDIENCE", "gateway")
	t.Setenv("BACKEND_URL", "http://backend:5000")
	t.Setenv("APP_ENV", "development")
	t.Setenv("PROXY_TIMEOUT_SECONDS", "15")
	for _, tc := range []struct {
		name, rps, burst string
		wantError        bool
	}{
		{"defaults", "", "", false},
		{"override", "20", "60", false},
		{"zero rate", "0", "30", true},
		{"negative rate", "-1", "30", true},
		{"nan", "NaN", "30", true},
		{"infinite", "+Inf", "30", true},
		{"zero burst", "10", "0", true},
		{"negative burst", "10", "-1", true},
	} {
		t.Run(tc.name, func(t *testing.T) {
			t.Setenv("RATE_LIMIT_RPS", tc.rps)
			t.Setenv("RATE_LIMIT_BURST", tc.burst)
			cfg, err := Load()
			if (err != nil) != tc.wantError {
				t.Fatalf("unexpected validation result: %v", err)
			}
			if tc.name == "defaults" && (cfg.RateLimitRPS != 10 || cfg.RateLimitBurst != 30) {
				t.Fatal("unexpected defaults")
			}
			if tc.name == "override" && (cfg.RateLimitRPS != 20 || cfg.RateLimitBurst != 60) {
				t.Fatal("override ignored")
			}
		})
	}
}
