// Package security: Keycloak JWKS support. Keycloak signs access tokens with
// RS256 using a per-realm keypair whose public half is published at
// {issuer}/protocol/openid-connect/certs. We fetch and cache those keys and
// verify tokens locally (no network round-trip to Keycloak per request),
// refreshing only when we see an unknown key id (kid).
package security

import (
	"crypto/rsa"
	"encoding/base64"
	"encoding/json"
	"fmt"
	"math/big"
	"net/http"
	"sync"
	"time"
)

type jwk struct {
	Kty string `json:"kty"`
	Kid string `json:"kid"`
	Alg string `json:"alg"`
	Use string `json:"use"`
	N   string `json:"n"`
	E   string `json:"e"`
}

type jwksResponse struct {
	Keys []jwk `json:"keys"`
}

// JWKSCache holds RSA public keys keyed by kid, refreshed from Keycloak.
type JWKSCache struct {
	jwksURL string
	client  *http.Client

	mu          sync.RWMutex
	keys        map[string]*rsa.PublicKey
	lastFetch   time.Time
	minInterval time.Duration // floor between forced refreshes, to blunt DoS via bogus kids
}

func NewJWKSCache(jwksURL string) *JWKSCache {
	return &JWKSCache{
		jwksURL:     jwksURL,
		client:      &http.Client{Timeout: 5 * time.Second},
		keys:        make(map[string]*rsa.PublicKey),
		minInterval: 30 * time.Second,
	}
}

// Get returns the public key for kid, refreshing the key set from Keycloak
// if kid is not currently cached (handles Keycloak's periodic key rotation).
func (c *JWKSCache) Get(kid string) (*rsa.PublicKey, error) {
	c.mu.RLock()
	key, ok := c.keys[kid]
	c.mu.RUnlock()
	if ok {
		return key, nil
	}

	if err := c.refresh(); err != nil {
		return nil, err
	}

	c.mu.RLock()
	defer c.mu.RUnlock()
	key, ok = c.keys[kid]
	if !ok {
		return nil, fmt.Errorf("security: unknown signing key id %q", kid)
	}
	return key, nil
}

func (c *JWKSCache) refresh() error {
	c.mu.Lock()
	if time.Since(c.lastFetch) < c.minInterval {
		c.mu.Unlock()
		return nil // rate-limit refreshes so a flood of bad kids can't hammer Keycloak
	}
	c.lastFetch = time.Now()
	c.mu.Unlock()

	req, err := http.NewRequest(http.MethodGet, c.jwksURL, nil)
	if err != nil {
		return err
	}
	resp, err := c.client.Do(req)
	if err != nil {
		return fmt.Errorf("fetch JWKS: %w", err)
	}
	defer resp.Body.Close()

	if resp.StatusCode != http.StatusOK {
		return fmt.Errorf("fetch JWKS: unexpected status %d", resp.StatusCode)
	}

	var parsed jwksResponse
	if err := json.NewDecoder(resp.Body).Decode(&parsed); err != nil {
		return fmt.Errorf("decode JWKS: %w", err)
	}

	newKeys := make(map[string]*rsa.PublicKey, len(parsed.Keys))
	for _, k := range parsed.Keys {
		if k.Kty != "RSA" || k.N == "" || k.E == "" {
			continue
		}
		pub, err := jwkToRSAPublicKey(k)
		if err != nil {
			continue
		}
		newKeys[k.Kid] = pub
	}

	c.mu.Lock()
	c.keys = newKeys
	c.mu.Unlock()
	return nil
}

func jwkToRSAPublicKey(k jwk) (*rsa.PublicKey, error) {
	nBytes, err := base64.RawURLEncoding.DecodeString(k.N)
	if err != nil {
		return nil, fmt.Errorf("decode modulus: %w", err)
	}
	eBytes, err := base64.RawURLEncoding.DecodeString(k.E)
	if err != nil {
		return nil, fmt.Errorf("decode exponent: %w", err)
	}

	n := new(big.Int).SetBytes(nBytes)
	e := new(big.Int).SetBytes(eBytes)

	return &rsa.PublicKey{N: n, E: int(e.Int64())}, nil
}
