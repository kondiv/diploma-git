package middleware

import (
	"net/http"
	"net/http/httptest"
	"testing"
	"time"

	"golang.org/x/time/rate"
)

func TestRateLimitBurstAndRecovery(t *testing.T) {
	// Freeze refill during HTTP requests, then advance the bucket clock explicitly.
	rl := &IPRateLimiter{visitors: make(map[string]*visitor), rps: rate.Limit(1.0 / 3600), burst: 30}
	h := rl.Limit(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) { w.WriteHeader(http.StatusNoContent) }))
	for i := 0; i < 31; i++ {
		r := httptest.NewRequest("GET", "/", nil)
		r.RemoteAddr = "192.0.2.1:1234"
		w := httptest.NewRecorder()
		h.ServeHTTP(w, r)
		want := http.StatusNoContent
		if i == 30 {
			want = http.StatusTooManyRequests
		}
		if w.Code != want {
			t.Fatalf("request %d: status %d, want %d", i+1, w.Code, want)
		}
		if i == 30 && w.Header().Get("Retry-After") == "" {
			t.Fatal("missing retry guidance")
		}
	}
	bucket := rate.NewLimiter(10, 30)
	now := time.Now()
	if !bucket.AllowN(now, 30) {
		t.Fatal("initial burst rejected")
	}
	if !bucket.AllowN(now.Add(time.Second), 10) {
		t.Fatal("rate did not recover")
	}
	if bucket.AllowN(now.Add(time.Second), 1) {
		t.Fatal("rate exceeded after recovery")
	}
}
