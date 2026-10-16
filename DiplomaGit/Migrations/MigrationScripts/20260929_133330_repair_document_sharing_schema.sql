BEGIN;

-- Объединено из 20260928_143531_add_document_api_and_access_requests.sql

ALTER TABLE documents
    ALTER COLUMN template_id DROP NOT NULL,
    ALTER COLUMN storage_key DROP NOT NULL,
    ADD COLUMN style_id uuid,
    ADD COLUMN content jsonb NOT NULL DEFAULT '{}'::jsonb;

UPDATE documents AS document
SET style_id = template.style_id
FROM document_templates AS template
WHERE document.template_id = template.id;

ALTER TABLE documents
    ADD CONSTRAINT ck_documents_content_object
        CHECK (jsonb_typeof(content) = 'object'),
    ADD CONSTRAINT fk_documents_styles_style_id
        FOREIGN KEY (style_id) REFERENCES document_styles (id) ON DELETE RESTRICT;

CREATE INDEX ix_documents_style_id ON documents (style_id);

DROP INDEX ux_documents_storage_key;
CREATE UNIQUE INDEX ux_documents_storage_key
    ON documents (storage_key)
    WHERE storage_key IS NOT NULL;

CREATE TABLE document_access_requests
(
    id                   uuid                     NOT NULL,
    document_id          uuid                     NOT NULL,
    requested_by_user_id uuid                     NOT NULL,
    recipient_user_id    uuid                     NOT NULL,
    permission           varchar(32)              NOT NULL,
    status               varchar(32)              NOT NULL,
    created_at_utc       timestamp with time zone NOT NULL,
    resolved_at_utc      timestamp with time zone,
    CONSTRAINT pk_document_access_requests PRIMARY KEY (id),
    CONSTRAINT ck_document_access_requests_users_differ
        CHECK (requested_by_user_id <> recipient_user_id),
    CONSTRAINT ck_document_access_requests_permission
        CHECK (permission IN ('View', 'Edit', 'ManageGit')),
    CONSTRAINT ck_document_access_requests_status
        CHECK (status IN ('Pending', 'Accepted', 'Rejected')),
    CONSTRAINT fk_document_access_requests_documents_document_id
        FOREIGN KEY (document_id) REFERENCES documents (id) ON DELETE CASCADE,
    CONSTRAINT fk_document_access_requests_users_requested_by_user_id
        FOREIGN KEY (requested_by_user_id) REFERENCES users (id) ON DELETE RESTRICT,
    CONSTRAINT fk_document_access_requests_users_recipient_user_id
        FOREIGN KEY (recipient_user_id) REFERENCES users (id) ON DELETE RESTRICT
);

CREATE INDEX ix_document_access_requests_document_id
    ON document_access_requests (document_id);

CREATE INDEX ix_document_access_requests_recipient_user_id
    ON document_access_requests (recipient_user_id);

CREATE INDEX ix_document_access_requests_requested_by_user_id
    ON document_access_requests (requested_by_user_id);

CREATE UNIQUE INDEX ux_document_access_requests_pending
    ON document_access_requests (document_id, recipient_user_id, permission)
    WHERE status = 'Pending';


-- Объединено из 20260928_155145_create_user_access.sql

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


-- Объединено из 20260929_130108_add_document_share_links.sql

ALTER TABLE user_access
    ADD COLUMN can_comment boolean NOT NULL DEFAULT FALSE;

UPDATE user_access
SET can_comment = can_edit OR can_manage_git,
    can_edit = can_edit OR can_manage_git;

ALTER TABLE user_access
    DROP CONSTRAINT ck_user_access_edit_requires_view,
    DROP CONSTRAINT ck_user_access_git_requires_view,
    DROP CONSTRAINT ck_user_access_at_least_one_permission,
    ADD CONSTRAINT ck_user_access_at_least_one_permission
        CHECK (can_view OR can_comment OR can_edit OR can_manage_git),
    ADD CONSTRAINT ck_user_access_comment_requires_view
        CHECK (NOT can_comment OR can_view),
    ADD CONSTRAINT ck_user_access_edit_requires_comment
        CHECK (NOT can_edit OR can_comment),
    ADD CONSTRAINT ck_user_access_git_requires_edit
        CHECK (NOT can_manage_git OR can_edit);

CREATE TABLE document_share_links
(
    id                 uuid                     NOT NULL,
    document_id        uuid                     NOT NULL,
    created_by_user_id uuid                     NOT NULL,
    token_hash         varchar(64)              NOT NULL,
    permission         varchar(32)              NOT NULL,
    expires_at_utc     timestamp with time zone NOT NULL,
    claimed_by_user_id uuid,
    claimed_at_utc     timestamp with time zone,
    created_at_utc     timestamp with time zone NOT NULL,
    CONSTRAINT pk_document_share_links PRIMARY KEY (id),
    CONSTRAINT ck_document_share_links_token_hash_not_blank
        CHECK (length(btrim(token_hash)) > 0),
    CONSTRAINT ck_document_share_links_permission
        CHECK (permission IN ('View', 'Comment', 'Edit', 'ManageGit')),
    CONSTRAINT ck_document_share_links_claim_state
        CHECK ((claimed_by_user_id IS NULL) = (claimed_at_utc IS NULL)),
    CONSTRAINT fk_document_share_links_documents_document_id
        FOREIGN KEY (document_id) REFERENCES documents (id) ON DELETE CASCADE,
    CONSTRAINT fk_document_share_links_users_created_by_user_id
        FOREIGN KEY (created_by_user_id) REFERENCES users (id) ON DELETE RESTRICT,
    CONSTRAINT fk_document_share_links_users_claimed_by_user_id
        FOREIGN KEY (claimed_by_user_id) REFERENCES users (id) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX ux_document_share_links_token_hash
    ON document_share_links (token_hash);

CREATE INDEX ix_document_share_links_document_id
    ON document_share_links (document_id);

CREATE INDEX ix_document_share_links_created_by_user_id
    ON document_share_links (created_by_user_id);

CREATE INDEX ix_document_share_links_claimed_by_user_id
    ON document_share_links (claimed_by_user_id);


ALTER TABLE user_access
    ADD COLUMN IF NOT EXISTS can_comment boolean NOT NULL DEFAULT FALSE;

UPDATE user_access
SET can_comment = can_comment OR can_edit OR can_manage_git,
    can_edit = can_edit OR can_manage_git;

ALTER TABLE user_access
    DROP CONSTRAINT IF EXISTS ck_user_access_at_least_one_permission,
    DROP CONSTRAINT IF EXISTS ck_user_access_comment_requires_view,
    DROP CONSTRAINT IF EXISTS ck_user_access_edit_requires_view,
    DROP CONSTRAINT IF EXISTS ck_user_access_edit_requires_comment,
    DROP CONSTRAINT IF EXISTS ck_user_access_git_requires_view,
    DROP CONSTRAINT IF EXISTS ck_user_access_git_requires_edit,
    ADD CONSTRAINT ck_user_access_at_least_one_permission
        CHECK (can_view OR can_comment OR can_edit OR can_manage_git),
    ADD CONSTRAINT ck_user_access_comment_requires_view
        CHECK (NOT can_comment OR can_view),
    ADD CONSTRAINT ck_user_access_edit_requires_comment
        CHECK (NOT can_edit OR can_comment),
    ADD CONSTRAINT ck_user_access_git_requires_edit
        CHECK (NOT can_manage_git OR can_edit);

CREATE TABLE IF NOT EXISTS document_share_links
(
    id                 uuid                     NOT NULL,
    document_id        uuid                     NOT NULL,
    created_by_user_id uuid                     NOT NULL,
    token_hash         varchar(64)              NOT NULL,
    permission         varchar(32)              NOT NULL,
    expires_at_utc     timestamp with time zone NOT NULL,
    claimed_by_user_id uuid,
    claimed_at_utc     timestamp with time zone,
    created_at_utc     timestamp with time zone NOT NULL
);

ALTER TABLE document_share_links
    ADD COLUMN IF NOT EXISTS claimed_by_user_id uuid,
    ADD COLUMN IF NOT EXISTS claimed_at_utc timestamp with time zone;

ALTER TABLE document_share_links
    DROP CONSTRAINT IF EXISTS ck_document_share_links_token_hash_not_blank,
    DROP CONSTRAINT IF EXISTS ck_document_share_links_permission,
    DROP CONSTRAINT IF EXISTS ck_document_share_links_claim_state,
    ADD CONSTRAINT ck_document_share_links_token_hash_not_blank
        CHECK (length(btrim(token_hash)) > 0),
    ADD CONSTRAINT ck_document_share_links_permission
        CHECK (permission IN ('View', 'Comment', 'Edit', 'ManageGit')),
    ADD CONSTRAINT ck_document_share_links_claim_state
        CHECK ((claimed_by_user_id IS NULL) = (claimed_at_utc IS NULL));

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'pk_document_share_links') THEN
        ALTER TABLE document_share_links
            ADD CONSTRAINT pk_document_share_links PRIMARY KEY (id);
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conname = 'fk_document_share_links_documents_document_id'
    ) THEN
        ALTER TABLE document_share_links
            ADD CONSTRAINT fk_document_share_links_documents_document_id
                FOREIGN KEY (document_id) REFERENCES documents (id) ON DELETE CASCADE;
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conname = 'fk_document_share_links_users_created_by_user_id'
    ) THEN
        ALTER TABLE document_share_links
            ADD CONSTRAINT fk_document_share_links_users_created_by_user_id
                FOREIGN KEY (created_by_user_id) REFERENCES users (id) ON DELETE RESTRICT;
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conname = 'fk_document_share_links_users_claimed_by_user_id'
    ) THEN
        ALTER TABLE document_share_links
            ADD CONSTRAINT fk_document_share_links_users_claimed_by_user_id
                FOREIGN KEY (claimed_by_user_id) REFERENCES users (id) ON DELETE RESTRICT;
    END IF;
END $$;

CREATE UNIQUE INDEX IF NOT EXISTS ux_document_share_links_token_hash
    ON document_share_links (token_hash);

CREATE INDEX IF NOT EXISTS ix_document_share_links_document_id
    ON document_share_links (document_id);

CREATE INDEX IF NOT EXISTS ix_document_share_links_created_by_user_id
    ON document_share_links (created_by_user_id);

CREATE INDEX IF NOT EXISTS ix_document_share_links_claimed_by_user_id
    ON document_share_links (claimed_by_user_id);


COMMIT;
