package server

import (
	"bufio"
	"bytes"
	"crypto/rand"
	"crypto/rsa"
	"encoding/base64"
	"encoding/json"
	"fmt"
	"log/slog"
	"math/big"
	"net"
	"net/http"
	"net/http/httptest"
	"strings"
	"sync/atomic"
	"testing"
	"time"

	"authgateway/internal/config"
	"github.com/golang-jwt/jwt/v5"
)

func TestProtectedProxy(t *testing.T) {
	// Arrange: shared signing keys, JWKS endpoint, upstream and gateway.
	key, err := rsa.GenerateKey(rand.Reader, 2048)
	if err != nil {
		t.Fatal(err)
	}
	otherKey, err := rsa.GenerateKey(rand.Reader, 2048)
	if err != nil {
		t.Fatal(err)
	}
	jwks := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		_ = json.NewEncoder(w).Encode(map[string]any{"keys": []any{map[string]string{
			"kty": "RSA", "kid": "test", "alg": "RS256",
			"n": base64.RawURLEncoding.EncodeToString(key.N.Bytes()),
			"e": base64.RawURLEncoding.EncodeToString(big.NewInt(int64(key.E)).Bytes()),
		}}})
	}))
	defer jwks.Close()
	const issuer = "https://issuer.example/realms/test"
	const audience = "my-gateway-client"
	type observation struct {
		header               http.Header
		path, rawPath, query string
	}
	received := make(chan observation, 10)
	var calls atomic.Int32
	backend := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		calls.Add(1)
		received <- observation{r.Header.Clone(), r.URL.Path, r.URL.RawPath, r.URL.RawQuery}
		// Independently validate at the resource server, without trusting X-User-*.
		token, err := jwt.Parse(strings.TrimPrefix(r.Header.Get("Authorization"), "Bearer "),
			func(*jwt.Token) (any, error) { return &key.PublicKey, nil },
			jwt.WithValidMethods([]string{"RS256"}), jwt.WithIssuer(issuer),
			jwt.WithAudience(audience), jwt.WithExpirationRequired())
		if err != nil || token.Claims.(jwt.MapClaims)["sub"] != "real-user" {
			w.WriteHeader(http.StatusUnauthorized)
			return
		}
		w.WriteHeader(http.StatusNoContent)
	}))
	defer backend.Close()
	srv, err := New(&config.Config{KeycloakIssuerURL: issuer, KeycloakAudience: audience,
		KeycloakJWKSURL: jwks.URL, BackendURL: backend.URL, RateLimitRPS: 10000, RateLimitBurst: 100})
	if err != nil {
		t.Fatal(err)
	}
	var logs bytes.Buffer
	oldLogger := slog.Default()
	slog.SetDefault(slog.New(slog.NewTextHandler(&logs, nil)))
	defer slog.SetDefault(oldLogger)

	for _, name := range []string{"valid", "connection authorization", "array audience", "hub query", "query other endpoint", "hub invalid query", "hub duplicate query", "missing", "duplicate authorization", "malformed", "expired", "no expiry", "future nbf", "wrong signature", "wrong issuer", "missing issuer", "wrong audience matching azp", "missing audience", "wrong algorithm", "admin", "missing subject", "no roles", "client role only", "unknown role", "unknown route", "wrong method", "upstream failure"} {
		t.Run(name, func(t *testing.T) {
			claims := jwt.MapClaims{"realm_access": map[string]any{"roles": []string{"user"}}, "iss": issuer, "sub": "real-user", "aud": audience,
				"azp": audience, "exp": time.Now().Add(time.Hour).Unix(),
				"preferred_username": "user", "email": "user@example.com", "email_verified": true}
			var signingKey any = key
			var method jwt.SigningMethod = jwt.SigningMethodRS256
			want := http.StatusUnauthorized
			switch name {
			case "valid", "connection authorization", "admin", "hub query":
				want = http.StatusNoContent
			case "array audience":
				claims["aud"] = []string{"account", audience}
				want = http.StatusNoContent
			case "expired":
				claims["exp"] = time.Now().Add(-time.Hour).Unix()
			case "no expiry":
				delete(claims, "exp")
			case "future nbf":
				claims["nbf"] = time.Now().Add(time.Hour).Unix()
			case "wrong signature":
				signingKey = otherKey
			case "wrong issuer":
				claims["iss"] = "https://wrong.example"
			case "missing issuer":
				delete(claims, "iss")
			case "wrong audience matching azp":
				claims["aud"] = "other"
			case "missing audience":
				delete(claims, "aud")
			case "wrong algorithm":
				method = jwt.SigningMethodHS256
				signingKey = []byte("test-only-secret")
			case "upstream failure":
				backend.Close()
				want = http.StatusBadGateway
			}
			if name == "missing subject" {
				delete(claims, "sub")
			}
			if name == "admin" {
				claims["realm_access"] = map[string]any{"roles": []string{"admin"}}
			}
			if name == "no roles" || name == "client role only" || name == "unknown role" {
				delete(claims, "realm_access")
				want = http.StatusForbidden
				if name == "client role only" {
					claims["resource_access"] = map[string]any{audience: map[string]any{"roles": []string{"admin"}}}
				}
				if name == "unknown role" {
					claims["realm_access"] = map[string]any{"roles": []string{"Reviewer"}}
				}
			}
			if name == "unknown route" {
				want = http.StatusNotFound
			}
			if name == "wrong method" {
				want = http.StatusMethodNotAllowed
			}
			token := jwt.NewWithClaims(method, claims)
			token.Header["kid"] = "test"
			raw, err := token.SignedString(signingKey)
			if err != nil {
				t.Fatal(err)
			}
			header := "Bearer " + raw
			req := httptest.NewRequest("GET", "http://gateway/api/v1/groups?search=a%2Fb&version=1", nil)
			if name == "unknown route" {
				// Published document routes must not open their prefix: unimplemented history stays 404.
				req.URL.Path = "/api/v1/documents/01900000-0000-7000-8000-000000000003/history"
			}
			if name == "wrong method" {
				req.Method = "PUT"
			}
			if name != "missing" && !strings.Contains(name, "query") {
				req.Header.Set("Authorization", header)
			}
			if name == "hub query" {
				req = httptest.NewRequest("GET", "http://gateway/api/v1/notifications/hub?access_token="+raw+"&id=test", nil)
			}
			if name == "query other endpoint" {
				req.URL.RawQuery = "access_token=" + raw
			}
			if name == "hub invalid query" {
				req = httptest.NewRequest("GET", "http://gateway/api/v1/notifications/hub?access_token=invalid-secret-token", nil)
			}
			if name == "hub duplicate query" {
				req = httptest.NewRequest("GET", "http://gateway/api/v1/notifications/hub?access_token="+raw+"&access_token="+raw, nil)
			}
			if name == "duplicate authorization" {
				req.Header.Add("Authorization", "Bearer another-token")
			}
			if name == "malformed" {
				req.Header.Set("Authorization", "Bearer invalid-secret-token")
			}
			if name == "connection authorization" {
				req.Header.Set("Connection", "Authorization")
			}
			for _, h := range []string{"X-User-Id", "X-User-Email", "X-User-Username", "X-User-Roles", "X-User-Custom"} {
				req.Header.Set(h, "spoofed-admin")
			}
			req.Header["x-uSeR-extra"] = []string{"spoofed-admin"}
			before := calls.Load()
			response := httptest.NewRecorder()

			// Act
			srv.Handler.ServeHTTP(response, req)

			// Assert
			if response.Code != want {
				t.Fatalf("status %d, want %d", response.Code, want)
			}
			if want == http.StatusNoContent {
				got := <-received
				if got.header.Get("Authorization") != header {
					t.Error("original Authorization changed")
				}
				for h := range got.header {
					if strings.HasPrefix(strings.ToLower(h), "x-user-") {
						t.Errorf("identity header forwarded: %s", h)
					}
				}
				if name == "hub query" {
					if got.path != "/api/v1/notifications/hub" || got.query != "id=test" {
						t.Error("hub query token was not removed")
					}
				} else if got.path != "/api/v1/groups" || got.query != "search=a%2Fb&version=1" {
					t.Error("upstream URL changed")
				}
			} else if calls.Load() != before {
				t.Error("rejected request reached upstream")
			}
			for _, secret := range []string{raw, "invalid-secret-token", "another-token"} {
				if strings.Contains(logs.String(), secret) || strings.Contains(response.Body.String(), secret) {
					t.Error("token leaked to log or response")
				}
			}
		})
	}
}

func TestNotificationWebsocketSurvivesProxyTimeoutAndLogger(t *testing.T) {
	// Arrange
	key, err := rsa.GenerateKey(rand.Reader, 2048)
	if err != nil {
		t.Fatal(err)
	}
	jwks := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		_ = json.NewEncoder(w).Encode(map[string]any{"keys": []any{map[string]string{
			"kty": "RSA", "kid": "test", "alg": "RS256", "n": base64.RawURLEncoding.EncodeToString(key.N.Bytes()),
			"e": base64.RawURLEncoding.EncodeToString(big.NewInt(int64(key.E)).Bytes()),
		}}})
	}))
	defer jwks.Close()
	token := jwt.NewWithClaims(jwt.SigningMethodRS256, jwt.MapClaims{"realm_access": map[string]any{"roles": []string{"user"}}, "iss": "https://issuer.test", "sub": "user", "aud": "gateway", "exp": time.Now().Add(time.Hour).Unix()})
	token.Header["kid"] = "test"
	raw, err := token.SignedString(key)
	if err != nil {
		t.Fatal(err)
	}
	backend := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		if r.Header.Get("Authorization") != "Bearer "+raw || r.URL.Query().Has("access_token") {
			t.Error("validated token not forwarded securely")
			w.WriteHeader(http.StatusUnauthorized)
			return
		}
		time.Sleep(30 * time.Millisecond)
		conn, rw, err := http.NewResponseController(w).Hijack()
		if err != nil {
			t.Error(err)
			return
		}
		defer conn.Close()
		_, _ = rw.WriteString("HTTP/1.1 101 Switching Protocols\r\nConnection: Upgrade\r\nUpgrade: websocket\r\n\r\n")
		_ = rw.Flush()
		value, err := rw.ReadByte()
		if err == nil {
			_ = rw.WriteByte(value)
			_ = rw.Flush()
		}
	}))
	defer backend.Close()
	srv, err := New(&config.Config{KeycloakIssuerURL: "https://issuer.test", KeycloakAudience: "gateway", KeycloakJWKSURL: jwks.URL,
		BackendURL: backend.URL, ProxyTimeout: 10 * time.Millisecond, RateLimitRPS: 100, RateLimitBurst: 10})
	if err != nil {
		t.Fatal(err)
	}
	gateway := httptest.NewServer(srv.Handler)
	defer gateway.Close()

	// Act
	conn, err := net.Dial("tcp", strings.TrimPrefix(gateway.URL, "http://"))
	if err != nil {
		t.Fatal(err)
	}
	defer conn.Close()
	_ = conn.SetDeadline(time.Now().Add(5 * time.Second))
	_, err = fmt.Fprintf(conn, "GET /api/v1/notifications/hub?access_token=%s HTTP/1.1\r\nHost: gateway\r\nConnection: Upgrade\r\nUpgrade: websocket\r\n\r\n", raw)
	if err != nil {
		t.Fatal(err)
	}
	reader := bufio.NewReader(conn)
	response, err := http.ReadResponse(reader, &http.Request{Method: "GET"})
	if err != nil {
		t.Fatal(err)
	}
	var value byte
	var exchangeError error
	if response.StatusCode == http.StatusSwitchingProtocols {
		_, exchangeError = conn.Write([]byte{'x'})
		if exchangeError == nil {
			value, exchangeError = reader.ReadByte()
		}
	}

	// Assert
	if response.StatusCode != http.StatusSwitchingProtocols {
		t.Fatalf("status %d, want 101", response.StatusCode)
	}
	if exchangeError != nil || value != 'x' {
		t.Fatalf("upgraded tunnel failed: %v", exchangeError)
	}
}
