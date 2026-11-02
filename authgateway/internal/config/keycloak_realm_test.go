package config

import (
	"encoding/json"
	"os"
	"path/filepath"
	"reflect"
	"runtime"
	"strings"
	"testing"
)

// Guard the two supported provisioning paths: Compose realm import and manual
// client import into an existing realm. These tests do not replace live OIDC tests.
func TestKeycloakProvisioningContract(t *testing.T) {
	_, source, _, _ := runtime.Caller(0)
	root := filepath.Join(filepath.Dir(source), "..", "..", "..")
	read := func(path string, dest any) {
		t.Helper()
		data, err := os.ReadFile(filepath.Join(root, path))
		if err != nil {
			t.Fatal(err)
		}
		// Same defaults as compose.yaml; do not expand the process environment,
		// which may contain real credentials.
		data = []byte(strings.NewReplacer(
			"${FRONTEND_ORIGIN}", "http://localhost:4000",
			"${FRONTEND_DEV_ORIGIN}", "http://localhost:5173",
			"${FRONTEND_ALT_ORIGIN}", "http://localhost:3000",
		).Replace(string(data)))
		if err := json.Unmarshal(data, dest); err != nil {
			t.Fatal(err)
		}
	}
	type client struct {
		ClientID                  string `json:"clientId"`
		PublicClient              bool
		StandardFlowEnabled       bool
		ImplicitFlowEnabled       bool
		DirectAccessGrantsEnabled bool
		ServiceAccountsEnabled    bool
		RedirectURIs              []string
		WebOrigins                []string
		Attributes                map[string]string
		DefaultClientScopes       []string
	}
	var realm struct {
		RegistrationAllowed, VerifyEmail, ResetPasswordAllowed bool
		DuplicateEmailsAllowed                                 bool
		SMTPServer                                             map[string]string
		Clients                                                []client
		ResetCredentialsFlow                                   string
		AuthenticationFlows                                    []struct {
			Alias                    string
			AuthenticationExecutions []struct{ Authenticator, Requirement string }
		}
	}
	read("myrealm.json", &realm)
	if !realm.RegistrationAllowed || !realm.VerifyEmail || !realm.ResetPasswordAllowed || realm.DuplicateEmailsAllowed {
		t.Fatal("registration, email verification and recovery must be enabled, duplicate emails disabled")
	}
	if realm.SMTPServer["password"] != "${SMTP_PASSWORD}" || realm.SMTPServer["user"] != "${SMTP_USER}" {
		t.Fatal("SMTP credentials must remain environment placeholders")
	}
	if realm.SMTPServer["auth"] != "true" || realm.SMTPServer["starttls"] != "true" || realm.SMTPServer["ssl"] != "false" {
		t.Fatal("SMTP must use authenticated STARTTLS")
	}
	required := map[string]bool{"reset-credentials-choose-user": false, "reset-credential-email": false, "reset-password": false}
	for _, flow := range realm.AuthenticationFlows {
		if flow.Alias == realm.ResetCredentialsFlow {
			for _, execution := range flow.AuthenticationExecutions {
				if _, ok := required[execution.Authenticator]; ok {
					required[execution.Authenticator] = execution.Requirement == "REQUIRED"
				}
			}
		}
	}
	for name, enabled := range required {
		if !enabled {
			t.Errorf("password recovery must require %s", name)
		}
	}
	var manual client
	read("front/react/keycloak/diplomagit-frontend-client.json", &manual)
	found := false
	for _, c := range realm.Clients {
		if c.ClientID != "diplomagit-frontend" {
			continue
		}
		found = true
		if !reflect.DeepEqual(c, manual) {
			t.Error("manual SPA import and default realm import differ")
		}
		if !c.PublicClient || !c.StandardFlowEnabled || c.ImplicitFlowEnabled || c.DirectAccessGrantsEnabled || c.ServiceAccountsEnabled || c.Attributes["pkce.code.challenge.method"] != "S256" {
			t.Error("SPA must use public Authorization Code + PKCE only")
		}
		want := []string{"http://localhost:5173/auth/callback", "http://localhost:4000/auth/callback", "http://localhost:3000/auth/callback"}
		if !reflect.DeepEqual(c.RedirectURIs, want) {
			t.Error("SPA callbacks must be exact local callback URLs, without wildcard redirects")
		}
		if strings.Contains(c.Attributes["post.logout.redirect.uris"], "*") {
			t.Error("logout must not allow wildcard redirects")
		}
	}
	if !found {
		t.Fatal("SPA client missing")
	}
}
