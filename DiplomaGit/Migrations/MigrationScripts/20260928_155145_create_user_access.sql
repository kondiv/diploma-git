BEGIN;

CREATE TABLE user_access
(
    user_id        uuid                     NOT NULL,
    document_id    uuid                     NOT NULL,
    can_view       boolean                  NOT NULL,
    can_edit       boolean                  NOT NULL,
    can_manage_git boolean                  NOT NULL,
    created_at_utc timestamp with time zone NOT NULL,
    updated_at_utc timestamp with time zone NOT NULL,
    CONSTRAINT pk_user_access PRIMARY KEY (user_id, document_id),
    CONSTRAINT ck_user_access_at_least_one_permission
        CHECK (can_view OR can_edit OR can_manage_git),
    CONSTRAINT ck_user_access_edit_requires_view
        CHECK (NOT can_edit OR can_view),
    CONSTRAINT ck_user_access_git_requires_view
        CHECK (NOT can_manage_git OR can_view),
    CONSTRAINT fk_user_access_users_user_id
        FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE RESTRICT,
    CONSTRAINT fk_user_access_documents_document_id
        FOREIGN KEY (document_id) REFERENCES documents (id) ON DELETE CASCADE
);

CREATE INDEX ix_user_access_document_id
    ON user_access (document_id);

INSERT INTO user_access
(
    user_id,
    document_id,
    can_view,
    can_edit,
    can_manage_git,
    created_at_utc,
    updated_at_utc
)
SELECT
    access_request.recipient_user_id,
    access_request.document_id,
    TRUE,
    bool_or(access_request.permission = 'Edit'),
    bool_or(access_request.permission = 'ManageGit'),
    min(access_request.created_at_utc),
    max(COALESCE(access_request.resolved_at_utc, access_request.created_at_utc))
FROM document_access_requests AS access_request
INNER JOIN documents AS document
    ON document.id = access_request.document_id
WHERE access_request.status = 'Accepted'
  AND document.group_id IS NULL
GROUP BY
    access_request.recipient_user_id,
    access_request.document_id;

COMMIT;
