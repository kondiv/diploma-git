package server

import (
	"authgateway/internal/middleware"
	"github.com/go-chi/chi/v5"
	"net/http"
)

// Register only implemented backend contracts. Policies concern global realm
// roles; ownership and group membership are still enforced by the backend.
func registerBackendRoutes(r chi.Router, proxy http.Handler) {
	routes := []struct{ method, path, role string }{
		{"GET", "/v1/users/me", "user"},
		{"PATCH", "/v1/users/me", "user"},
		{"PUT", "/v1/users/me/avatar", "user"},
		{"DELETE", "/v1/users/me/avatar", "user"},
		{"GET", "/v1/users/{userId}/avatar", "user"},
		{"GET", "/v1/users/{userId}/groups", "user"},
		{"GET", "/v1/users/{userId}", "user"},
		{"GET", "/v1/groups", "user"},
		{"POST", "/v1/groups", "user"},
		{"GET", "/v1/groups/{groupId}", "user"},
		{"PATCH", "/v1/groups/{groupId}", "user"},
		{"DELETE", "/v1/groups/{groupId}", "user"},
		{"PATCH", "/v1/groups/{groupId}/settings", "user"},
		{"POST", "/v1/groups/{groupId}/administration-transfer", "user"},
		{"POST", "/v1/groups/{groupId}/administration-transfer/accept", "user"},
		{"POST", "/v1/groups/{groupId}/administration-transfer/reject", "user"},
		{"DELETE", "/v1/groups/{groupId}/administration-transfer", "user"},
		{"GET", "/v1/groups/{groupId}/members", "user"},
		{"GET", "/v1/groups/{groupId}/members/{userId}", "user"},
		{"PATCH", "/v1/groups/{groupId}/members/{userId}", "user"},
		{"DELETE", "/v1/groups/{groupId}/members/{userId}", "user"},
		{"GET", "/v1/invitations", "user"},
		{"GET", "/v1/invitations/{id}", "user"},
		{"POST", "/v1/invitations/{id}/accept", "user"},
		{"POST", "/v1/invitations/{id}/reject", "user"},
		{"GET", "/v1/groups/{groupId}/invitations", "user"},
		{"POST", "/v1/groups/{groupId}/invitations", "user"},
		{"POST", "/v1/groups/{groupId}/invitations/{id}/resend", "user"},
		{"POST", "/v1/groups/{groupId}/invitations/{id}/cancel", "user"},
		{"GET", "/v1/notifications", "user"},
		{"POST", "/v1/notifications/{id}/read", "user"},
		{"GET", "/v1/notifications/hub", "user"},
		{"POST", "/v1/notifications/hub/negotiate", "user"},
		// Documents, files and styles (GW-1): DocumentsController, GroupDocumentsController,
		// DocumentStylesController, GroupDocumentStylesController and DocumentShareLinksController.
		{"GET", "/v1/documents", "user"},
		{"POST", "/v1/documents", "user"},
		{"POST", "/v1/documents/import", "user"},
		{"POST", "/v1/documents/migrate-draft", "user"},
		{"POST", "/v1/document-styles/preview", "user"},
		{"GET", "/v1/documents/{documentId}", "user"},
		{"PUT", "/v1/documents/{documentId}", "user"},
		{"DELETE", "/v1/documents/{documentId}", "user"},
		{"GET", "/v1/documents/{documentId}/file", "user"},
		{"GET", "/v1/documents/{documentId}/versions", "user"},
		{"POST", "/v1/documents/{documentId}/versions", "user"},
		{"GET", "/v1/documents/{documentId}/versions/{versionId}/preview", "user"},
		{"GET", "/v1/documents/{documentId}/versions/{versionId}/download", "user"},
		{"GET", "/v1/documents/{documentId}/editor", "user"},
		{"POST", "/v1/documents/{documentId}/editor", "user"},
		{"GET", "/v1/documents/{documentId}/layout", "user"},
		{"POST", "/v1/documents/{documentId}/layout", "user"},
		{"PUT", "/v1/documents/{documentId}/style", "user"},
		{"GET", "/v1/documents/{documentId}/users", "user"},
		{"GET", "/v1/documents/{documentId}/comments", "user"},
		{"POST", "/v1/documents/{documentId}/comments", "user"},
		{"POST", "/v1/documents/{documentId}/comments/{commentId}/resolve", "user"},
		{"POST", "/v1/documents/{documentId}/comments/{commentId}/reopen", "user"},
		{"DELETE", "/v1/documents/{documentId}/comments/{commentId}", "user"},
		{"GET", "/v1/documents/{documentId}/comments/{commentId}/replies", "user"},
		{"POST", "/v1/documents/{documentId}/comments/{commentId}/replies", "user"},
		{"POST", "/v1/documents/{documentId}/share-links", "user"},
		{"GET", "/v1/document-share-links/{token}/claim", "user"},
		{"GET", "/v1/groups/{groupId}/documents", "user"},
		{"POST", "/v1/groups/{groupId}/documents", "user"},
		{"DELETE", "/v1/groups/{groupId}/documents/{documentId}", "user"},
		{"GET", "/v1/document-styles", "user"},
		{"POST", "/v1/document-styles", "user"},
		{"PUT", "/v1/document-styles/{styleId}", "user"},
		{"DELETE", "/v1/document-styles/{styleId}", "user"},
		{"GET", "/v1/document-templates", "user"},
		{"POST", "/v1/document-templates", "user"},
		{"PUT", "/v1/document-templates/{templateId}", "user"},
		{"POST", "/v1/groups/{groupId}/document-templates", "user"},
		{"POST", "/v1/groups/{groupId}/document-styles", "user"},
	}
	for _, route := range routes {
		r.With(middleware.RequireRealmRole(route.role)).Method(route.method, route.path, proxy)
	}
}
