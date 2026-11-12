DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint
        WHERE conrelid = 'document_comments'::regclass AND conname = 'uq_document_comments_scope') THEN
        ALTER TABLE document_comments ADD CONSTRAINT uq_document_comments_scope UNIQUE(document_id, id);
    END IF;
END $$;

CREATE TABLE IF NOT EXISTS document_comment_replies (
    id uuid CONSTRAINT pk_document_comment_replies PRIMARY KEY,
    document_id uuid NOT NULL,
    comment_id uuid NOT NULL,
    author_user_id uuid NOT NULL CONSTRAINT fk_document_comment_replies_author REFERENCES users(id) ON DELETE RESTRICT,
    request_id uuid NOT NULL,
    text varchar(4000) NOT NULL CONSTRAINT ck_document_comment_replies_text CHECK (btrim(text) <> ''),
    created_at_utc timestamptz NOT NULL,
    updated_at_utc timestamptz NOT NULL,
    deleted_at_utc timestamptz,
    CONSTRAINT fk_document_comment_replies_comment FOREIGN KEY(document_id, comment_id)
        REFERENCES document_comments(document_id, id) ON DELETE CASCADE
);
ALTER TABLE document_comment_replies ADD COLUMN IF NOT EXISTS updated_at_utc timestamptz;
ALTER TABLE document_comment_replies ADD COLUMN IF NOT EXISTS deleted_at_utc timestamptz;
UPDATE document_comment_replies SET updated_at_utc = created_at_utc WHERE updated_at_utc IS NULL;
ALTER TABLE document_comment_replies ALTER COLUMN updated_at_utc SET NOT NULL;
CREATE INDEX IF NOT EXISTS ix_document_comment_replies_page ON document_comment_replies(document_id, comment_id, created_at_utc, id);
CREATE UNIQUE INDEX IF NOT EXISTS uq_document_comment_replies_request ON document_comment_replies(comment_id, author_user_id, request_id);
CREATE INDEX IF NOT EXISTS ix_document_comment_replies_author ON document_comment_replies(author_user_id);
