package server

import (
	"bytes"
	"crypto/rand"
	"crypto/rsa"
	"encoding/base64"
	"encoding/json"
	"io"
	"math/big"
	"net/http"
	"net/http/httptest"
	"net/url"
	"reflect"
	"strings"
	"testing"
	"time"

	"authgateway/internal/config"
	"github.com/golang-jwt/jwt/v5"
)

// These are the implemented backend contracts published by the gateway: users, groups,
// invitations, notifications, documents, files and styles.
// The upstream is a test double: business validation remains a backend concern.
func TestBackendContracts(t *testing.T) {
	const user = "01900000-0000-7000-8000-000000000001"
	const group = "01900000-0000-7000-8000-000000000002"
	const users = "/api/v1/users"
	const groups = "/api/v1/groups"
	const g = groups + "/" + group
	const member = g + "/members/" + user
	const document = "/api/v1/documents/01900000-0000-7000-8000-000000000003"
	const style = "/api/v1/document-styles/01900000-0000-7000-8000-000000000004"
	const docxType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
	const disposition = `attachment; filename="work.docx"; filename*=UTF-8''%D0%9A%D1%83%D1%80%D1%81%D0%BE%D0%B2%D0%B0%D1%8F.docx`
	const origin = "http://localhost:3000"
	const issuer = "https://issuer.example/realms/test"
	const audience = "my-gateway-client"
	key, err := rsa.GenerateKey(rand.Reader, 2048)
	if err != nil {
		t.Fatal(err)
	}
	jwks := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		_ = json.NewEncoder(w).Encode(map[string]any{"keys": []any{map[string]string{
			"kty": "RSA", "kid": "contracts", "alg": "RS256",
			"n": base64.RawURLEncoding.EncodeToString(key.N.Bytes()),
			"e": base64.RawURLEncoding.EncodeToString(big.NewInt(int64(key.E)).Bytes()),
		}}})
	}))
	defer jwks.Close()
	token := jwt.NewWithClaims(jwt.SigningMethodRS256, jwt.MapClaims{
		"realm_access": map[string]any{"roles": []string{"user"}}, "iss": issuer, "aud": audience, "sub": user, "exp": time.Now().Add(time.Hour).Unix(),
	})
	token.Header["kid"] = "contracts"
	raw, err := token.SignedString(key)
	if err != nil {
		t.Fatal(err)
	}
	authorization := "Bearer " + raw
	noRoleToken := jwt.NewWithClaims(jwt.SigningMethodRS256, jwt.MapClaims{
		"iss": issuer, "aud": audience, "sub": user, "exp": time.Now().Add(time.Hour).Unix(),
	})
	noRoleToken.Header["kid"] = "contracts"
	noRoleRaw, err := noRoleToken.SignedString(key)
	if err != nil {
		t.Fatal(err)
	}
	multipartBody := "--avatar-boundary\r\nContent-Disposition: form-data; name=\"file\"; filename=\"avatar.png\"\r\nContent-Type: image/png\r\n\r\n\x89PNG\x00\xff\r\n--avatar-boundary--\r\n"
	cases := []struct {
		method, path, body string
		status             int
	}{
		{"GET", users + "/me", "", 200},
		{"PATCH", users + "/me", `{"displayName":"Новое имя"}`, 200},
		{"PUT", users + "/me/avatar", multipartBody, 200},
		{"POST", "/api/v1/documents/import", multipartBody, 201},
		{"DELETE", users + "/me/avatar", "", 204},
		{"GET", users + "/" + user, "", 200},
		{"GET", users + "/" + user + "/avatar?v=abc", "", 200},
		{"GET", users + "/" + user + "/groups", "", 200},
		{"POST", groups, `{"name":"Группа"}`, 201},
		{"GET", groups + "?search=%D0%A2%D0%B5%D1%81%D1%82&page=2&pageSize=10", "", 200},
		{"GET", g, "", 200},
		{"PATCH", g, `{"name":"Новое название"}`, 200},
		{"DELETE", g, `{"confirmationName":"Точное название"}`, 200},
		{"PATCH", g + "/settings", `{"membersCanViewDocuments":true}`, 200},
		{"POST", g + "/administration-transfer", `{"targetUserId":"` + user + `"}`, 200},
		{"POST", g + "/administration-transfer/accept", "", 200},
		{"POST", g + "/administration-transfer/reject", "", 200},
		{"DELETE", g + "/administration-transfer", "", 200},
		{"GET", g + "/members", "", 200},
		{"GET", member, "", 200},
		{"PATCH", member, `{"role":"Reviewer"}`, 200},
		{"DELETE", member, "", 204},
		{"GET", "/api/v1/invitations", "", 200},
		{"GET", "/api/v1/invitations/" + user, "", 200},
		{"POST", "/api/v1/invitations/" + user + "/accept", "", 200},
		{"POST", "/api/v1/invitations/" + user + "/reject", "", 200},
		{"GET", g + "/invitations?page=1&pageSize=10", "", 200},
		{"POST", g + "/invitations", "{}", 200},
		{"POST", g + "/invitations/" + user + "/resend", "{}", 200},
		{"POST", g + "/invitations/" + user + "/cancel", "", 200},
		{"GET", "/api/v1/notifications?pageSize=10", "", 200},
		{"POST", "/api/v1/notifications/" + user + "/read", "", 200},
		{"GET", "/api/v1/notifications/hub?id=test", "", 200},
		{"POST", "/api/v1/notifications/hub/negotiate?negotiateVersion=1", "", 200},
		{"GET", "/api/v1/documents", "", 200},
		{"POST", "/api/v1/documents", `{"title":"Курсовая","styleId":null}`, 201},
		{"GET", document, "", 200},
		{"PUT", document, `{"title":"Курсовая","content":{"blocks":[{"type":"Heading1","text":"Введение"}]}}`, 200},
		{"DELETE", document, "", 204},
		{"GET", document + "/file", "", 200},
		{"GET", document + "/versions", "", 200},
		{"POST", document + "/versions", "{}", 200},
		{"GET", document + "/versions/1234567890123456789012345678901234567890/preview", "", 200},
		{"GET", document + "/versions/1234567890123456789012345678901234567890/download", "", 200},
		{"GET", document + "/layout", "", 200},
		{"POST", document + "/layout", `{"content":{"blocks":[{"type":"Paragraph","text":"Черновик"}]}}`, 200},
		{"PUT", document + "/style", `{"styleId":"01900000-0000-7000-8000-000000000004"}`, 200},
		{"GET", document + "/users", "", 200},
		{"GET", document + "/comments", "", 200},
		{"POST", document + "/comments", `{"commitSha":"abc","blockId":"01900000-0000-7000-8000-000000000005","rangeStart":0,"rangeEnd":4,"text":"Замечание"}`, 201},
		{"POST", document + "/comments/" + user + "/resolve", "", 200},
		{"POST", document + "/comments/" + user + "/reopen", "", 200},
		{"DELETE", document + "/comments/" + user, "", 204},
		{"GET", document + "/comments/" + user + "/replies?page=2&pageSize=30", "", 200},
		{"POST", document + "/comments/" + user + "/replies", `{"requestId":"` + user + `","text":"Ответ на замечание"}`, 200},
		{"POST", document + "/share-links", `{"permission":"Comment"}`, 201},
		{"GET", "/api/v1/document-share-links/token-%2B%2F%3D/claim", "", 200},
		{"GET", g + "/documents", "", 200},
		{"POST", g + "/documents", `{"title":"Групповая работа"}`, 201},
		{"DELETE", g + "/documents/01900000-0000-7000-8000-000000000003", "", 204},
		{"GET", "/api/v1/document-styles", "", 200},
		{"POST", "/api/v1/document-styles", `{"name":"Мой стиль","definition":{}}`, 200},
		{"PUT", style, `{"name":"Мой стиль","definition":{}}`, 200},
		{"POST", g + "/document-styles", `{"name":"Стиль группы","definition":{}}`, 200},
	}
	for _, tc := range cases {
		t.Run(tc.method+" "+tc.path, func(t *testing.T) {
			contentType := ""
			if tc.body != "" {
				contentType = "application/json"
			}
			if tc.body == multipartBody {
				contentType = "multipart/form-data; boundary=avatar-boundary"
			}
			responseType, responseBody := "application/json", `{"upstream":"unchanged"}`
			if strings.Contains(tc.path, "/avatar?v=") {
				responseType, responseBody = "image/png", "\x89PNG\x00\xff"
			}
			// DOCX download: the binary body and Content-Disposition must reach the browser unchanged.
			isFile := strings.HasSuffix(tc.path, "/file")
			if isFile {
				responseType, responseBody = docxType, "PK\x03\x04\x00\xff\r\n"
			}
			if tc.status == 204 {
				responseBody = ""
			}
			calls := make(chan struct{}, 8)
			expectedURL, err := url.ParseRequestURI(tc.path)
			if err != nil {
				t.Fatal(err)
			}
			backend := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
				calls <- struct{}{}
				body, readErr := io.ReadAll(r.Body)
				if readErr != nil || string(body) != tc.body {
					t.Error("request body changed")
				}
				// Go's reverse proxy may reorder query parameters when reencoding them.
				// Compare every parameter and value, preserving repeated-value order.
				if r.Method != tc.method || r.URL.EscapedPath() != expectedURL.EscapedPath() || !reflect.DeepEqual(r.URL.Query(), expectedURL.Query()) {
					t.Errorf("method or URL changed: got %s %q, want %s %q", r.Method, r.URL.RequestURI(), tc.method, tc.path)
				}
				if r.Header.Get("Authorization") != authorization {
					t.Error("original bearer header changed")
				}
				if r.Header.Get("Content-Type") != contentType {
					t.Error("request content type changed")
				}
				for name := range r.Header {
					if strings.HasPrefix(strings.ToLower(name), "x-user-") {
						t.Error("spoofed identity forwarded")
					}
				}
				w.Header().Set("Content-Type", responseType)
				w.Header().Set("ETag", `"avatar-version"`)
				if isFile {
					w.Header().Set("Content-Disposition", disposition)
				}
				if tc.status == 201 {
					w.Header().Set("Location", g)
				}
				w.WriteHeader(tc.status)
				_, _ = io.WriteString(w, responseBody)
			}))
			defer backend.Close()
			srv, err := New(&config.Config{KeycloakIssuerURL: issuer, KeycloakAudience: audience,
				KeycloakJWKSURL: jwks.URL, BackendURL: backend.URL, AllowedOrigins: []string{origin}, RateLimitRPS: 1000, RateLimitBurst: 100})
			if err != nil {
				t.Fatal(err)
			}
			request := func(auth string) *http.Request {
				r := httptest.NewRequest(tc.method, "http://gateway"+tc.path, bytes.NewBufferString(tc.body))
				if auth != "" {
					r.Header.Set("Authorization", auth)
				}
				if contentType != "" {
					r.Header.Set("Content-Type", contentType)
				}
				r.Header.Set("Origin", origin)
				r.Header.Set("X-User-Roles", "admin")
				return r
			}
			for _, auth := range []string{"", "Bearer invalid"} {
				w := httptest.NewRecorder()
				srv.Handler.ServeHTTP(w, request(auth))
				if w.Code != 401 {
					t.Fatalf("unauthenticated status %d", w.Code)
				}
				if len(calls) != 0 {
					t.Fatal("unauthenticated request reached backend")
				}
			}
			preflight := httptest.NewRequest("OPTIONS", "http://gateway"+tc.path, nil)
			denied := httptest.NewRecorder()
			srv.Handler.ServeHTTP(denied, request("Bearer "+noRoleRaw))
			if denied.Code != http.StatusForbidden || len(calls) != 0 {
				t.Fatal("request without realm role was not rejected before upstream")
			}
			preflight.Header.Set("Origin", origin)
			preflight.Header.Set("Access-Control-Request-Method", tc.method)
			preflight.Header.Set("Access-Control-Request-Headers", "authorization,content-type")
			pw := httptest.NewRecorder()
			srv.Handler.ServeHTTP(pw, preflight)
			if pw.Code != 200 || pw.Header().Get("Access-Control-Allow-Origin") != origin || pw.Header().Get("Access-Control-Allow-Methods") != tc.method || len(calls) != 0 {
				t.Fatal("CORS preflight failed or reached backend")
			}
			w := httptest.NewRecorder()
			srv.Handler.ServeHTTP(w, request(authorization))
			if w.Code != tc.status || w.Body.String() != responseBody {
				t.Fatalf("upstream response changed: status %d", w.Code)
			}
			if len(calls) != 1 {
				t.Fatal("expected exactly one upstream call")
			}
			if w.Header().Get("Content-Type") != responseType || w.Header().Get("ETag") != `"avatar-version"` {
				t.Error("response metadata changed")
			}
			if tc.status == 201 && w.Header().Get("Location") != g {
				t.Error("created resource location changed")
			}
			if isFile && w.Header().Get("Content-Disposition") != disposition {
				t.Error("download file name changed")
			}
			if w.Header().Get("Access-Control-Allow-Origin") != origin {
				t.Error("missing CORS response")
			}
		})
	}
}
