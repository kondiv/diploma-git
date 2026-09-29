BEGIN;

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
