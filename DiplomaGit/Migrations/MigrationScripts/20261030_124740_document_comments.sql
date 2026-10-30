CREATE TABLE document_comments (
    id uuid CONSTRAINT pk_document_comments PRIMARY KEY,
    document_id uuid NOT NULL CONSTRAINT fk_document_comments_document REFERENCES documents(id) ON DELETE CASCADE,
    author_user_id uuid NOT NULL CONSTRAINT fk_document_comments_author REFERENCES users(id) ON DELETE RESTRICT,
    commit_sha varchar(64) NOT NULL,
    block_id uuid NOT NULL,
    range_start integer NOT NULL,
    range_end integer NOT NULL,
    selected_text_hash varchar(64) NOT NULL,
    selected_text_snapshot varchar(300) NOT NULL,
    text varchar(4000) NOT NULL,
    status varchar(20) NOT NULL,
    is_anchor_stale boolean NOT NULL DEFAULT FALSE,
    resolved_by_user_id uuid CONSTRAINT fk_document_comments_resolver REFERENCES users(id) ON DELETE RESTRICT,
    resolved_at_utc timestamptz,
    created_at_utc timestamptz NOT NULL,
    updated_at_utc timestamptz NOT NULL,
    CONSTRAINT ck_document_comments_range CHECK (range_start >= 0 AND range_end > range_start),
    CONSTRAINT ck_document_comments_text CHECK (btrim(text) <> ''),
    CONSTRAINT ck_document_comments_commit_sha CHECK (commit_sha ~ '^[a-f0-9]{64}$'),
    CONSTRAINT ck_document_comments_selected_text_hash CHECK (selected_text_hash ~ '^[a-f0-9]{64}$'),
    CONSTRAINT ck_document_comments_resolution CHECK (
        (status = 'Open' AND resolved_by_user_id IS NULL AND resolved_at_utc IS NULL)
        OR (status = 'Resolved' AND resolved_by_user_id IS NOT NULL AND resolved_at_utc IS NOT NULL))
);
CREATE INDEX ix_document_comments_document_created ON document_comments(document_id, created_at_utc);
CREATE INDEX ix_document_comments_document_status ON document_comments(document_id, status);
